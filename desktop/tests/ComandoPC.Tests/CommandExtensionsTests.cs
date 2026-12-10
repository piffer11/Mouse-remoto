using System.Collections.Concurrent;
using System.Text.Json;
using ComandoPC.Platform.Windows.Input;
using ComandoPC.Platform.Windows.Shell;
using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Tests;

/// <summary>Teclas de mídia/navegador, key.char, system.power e hello estendido (v0.2).</summary>
public class CommandExtensionsTests
{
    [Fact]
    public void Every_protocol_key_has_a_windows_mapping()
    {
        foreach (var key in KeyNames.Known)
            Assert.True(VirtualKeyMap.TryGet(key, out _), $"sem mapeamento: {key}");
    }

    [Theory]
    [InlineData("mediaplaypause", 0xB3)]
    [InlineData("volumemute", 0xAD)]
    [InlineData("volumeup", 0xAF)]
    [InlineData("browserback", 0xA6)]
    [InlineData("browserrefresh", 0xA8)]
    public void Media_and_browser_keys_use_the_global_windows_codes(string key, int code)
    {
        Assert.True(KeyNames.IsKnown(key));
        Assert.Equal(code, VirtualKeyMap.Get(key).Code);
        Assert.True(VirtualKeyMap.Get(key).Extended);
    }

    [Theory]
    [InlineData(">", null, true)]
    [InlineData("]", new[] { "ctrl" }, true)]
    [InlineData("€", null, true)]
    [InlineData("", null, false)]
    [InlineData("ab", null, false)]
    [InlineData("\n", null, false)]
    [InlineData("a", new[] { "ctrl", "ctrl" }, false)]
    [InlineData("a", new[] { "enter" }, false)]
    public void KeyChar_payload_validation(string text, string[]? mods, bool valid)
    {
        Assert.Equal(valid, new KeyCharPayload(text, mods).Validate() is null);
    }

    [Theory]
    [InlineData("shutdown", true)]
    [InlineData("restart", true)]
    [InlineData("logoff", true)]
    [InlineData("sleep", true)]
    [InlineData("lock", true)]
    [InlineData("hibernate", false)]
    [InlineData("", false)]
    public void Power_payload_accepts_only_known_actions(string action, bool valid)
    {
        Assert.Equal(valid, new PowerPayload(action).Validate() is null);
    }

    [Fact]
    public void Hello_without_new_fields_is_still_valid_and_new_fields_are_optional()
    {
        var nonce = Convert.ToBase64String(new byte[32]);
        var old = JsonSerializer.Deserialize<HelloPayload>(
            $$"""{"serverId":"{{Guid.NewGuid()}}","name":"PC","version":1,"nonce":"{{nonce}}"}""", ProtocolJson.Options)!;
        Assert.Null(old.Validate());
        Assert.Null(old.AppVersion);

        var json = JsonSerializer.Serialize(new HelloPayload(Guid.NewGuid().ToString(), "PC", 1, nonce, "0.2.0", "Windows 10.0.26300"),
            ProtocolJson.Options);
        Assert.Contains("\"appVersion\":\"0.2.0\"", json);
        Assert.Contains("\"os\":\"Windows 10.0.26300\"", json);
    }

    [Fact]
    public async Task Power_command_runs_the_requested_action_when_allowed()
    {
        var controller = new FakePowerController();
        var handler = new PowerCommandHandler(controller, () => true, NullEventLog.Instance, TimeSpan.Zero);

        await handler.HandleAsync(Context(MessageTypes.SystemPower, new PowerPayload(PowerActions.Lock)), CancellationToken.None);

        Assert.True(await controller.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal([PowerActions.Lock], controller.Executed);
    }

    [Fact]
    public async Task Power_command_is_refused_when_disabled_on_the_pc()
    {
        var controller = new FakePowerController();
        var handler = new PowerCommandHandler(controller, () => false, NullEventLog.Instance, TimeSpan.Zero);

        var ex = await Assert.ThrowsAsync<ProtocolException>(async () =>
            await handler.HandleAsync(Context(MessageTypes.SystemPower, new PowerPayload(PowerActions.Shutdown)), CancellationToken.None));

        Assert.Equal(ErrorCodes.PowerDisabled, ex.Code);
        Assert.False(await controller.WaitAsync(TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public async Task Power_command_with_unknown_action_is_rejected_before_execution()
    {
        var controller = new FakePowerController();
        var handler = new PowerCommandHandler(controller, () => true, NullEventLog.Instance, TimeSpan.Zero);

        var ex = await Assert.ThrowsAsync<ProtocolException>(async () =>
            await handler.HandleAsync(Context(MessageTypes.SystemPower, new PowerPayload("format_c")), CancellationToken.None));

        Assert.Equal(ErrorCodes.InvalidPayload, ex.Code);
        Assert.Empty(controller.Executed);
    }

    private static CommandContext Context<T>(string type, T payload) =>
        new(ProtocolJson.ParseEnvelope(ProtocolJson.Serialize(1, type, payload)), new FakeSession());

    private sealed class FakeSession : ISessionContext
    {
        public Guid DeviceId { get; } = Guid.NewGuid();
        public string DeviceName => "iPhone de teste";
        public HeldInputTracker HeldInputs { get; } = new();
        public Task SendAsync<T>(string type, T payload, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakePowerController : IPowerController
    {
        private readonly SemaphoreSlim _signal = new(0);
        public ConcurrentQueue<string> Executed { get; } = new();

        public void Execute(string action)
        {
            Executed.Enqueue(action);
            _signal.Release();
        }

        public Task<bool> WaitAsync(TimeSpan timeout) => _signal.WaitAsync(timeout);
    }
}
