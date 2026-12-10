using System.Collections.Concurrent;
using System.Net;
using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Tests;

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

internal sealed class InMemoryDeviceStore : IDeviceStore
{
    private readonly ConcurrentDictionary<Guid, DeviceRecord> _devices = new();
    public event Action? Changed;
    public IReadOnlyList<DeviceRecord> GetAll() => _devices.Values.ToList();
    public DeviceRecord? Find(Guid deviceId) => _devices.GetValueOrDefault(deviceId);
    public void Add(DeviceRecord device) { _devices[device.DeviceId] = device; Changed?.Invoke(); }
    public bool Remove(Guid deviceId) { var removed = _devices.TryRemove(deviceId, out _); if (removed) Changed?.Invoke(); return removed; }
    public void MarkSeen(Guid deviceId, DateTimeOffset when)
    {
        if (_devices.TryGetValue(deviceId, out var d)) _devices[deviceId] = d with { LastSeenAt = when };
    }
}

internal sealed class FixedApprover(bool approve) : IPairingApprover
{
    public int Calls;
    public Task<bool> ApproveAsync(string deviceName, IPAddress remoteAddress, CancellationToken ct)
    {
        Interlocked.Increment(ref Calls);
        return Task.FromResult(approve);
    }
}

internal sealed class RecordingReleaser : IHeldInputReleaser
{
    public readonly ConcurrentQueue<HeldInput> Released = new();
    public void Release(HeldInput input) => Released.Enqueue(input);
}

/// <summary>Handler de teste: registra comandos e simula teclas presas (sem tocar no sistema).</summary>
internal sealed class RecordingHandler : ICommandHandler
{
    public readonly ConcurrentQueue<Envelope> Received = new();
    public IReadOnlyCollection<string> MessageTypes { get; } =
        [Protocol.MessageTypes.MouseMove, Protocol.MessageTypes.KeyDown, Protocol.MessageTypes.KeyUp];

    public ValueTask HandleAsync(CommandContext context, CancellationToken ct)
    {
        var envelope = context.Envelope;
        switch (envelope.T)
        {
            case Protocol.MessageTypes.MouseMove:
                ProtocolJson.GetPayload<MouseMovePayload>(envelope);
                break;
            case Protocol.MessageTypes.KeyDown:
                context.Session.HeldInputs.Pressed(new HeldInput(HeldInputKind.Key, ProtocolJson.GetPayload<KeyStatePayload>(envelope).Key));
                break;
            case Protocol.MessageTypes.KeyUp:
                context.Session.HeldInputs.Released(new HeldInput(HeldInputKind.Key, ProtocolJson.GetPayload<KeyStatePayload>(envelope).Key));
                break;
        }
        Received.Enqueue(envelope);
        return ValueTask.CompletedTask;
    }
}

/// <summary>Servidor real (TLS em loopback, porta aleatória) com dependências de teste.</summary>
internal sealed class ServerFixture : IAsyncDisposable
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private static readonly Lazy<ServerIdentity> SharedIdentity = new(ServerIdentity.CreateEphemeral);

    public ServerFixture(ServerOptions? options = null, bool approve = true)
    {
        Options = (options ?? new ServerOptions()) with { Port = 0, ListenAddress = IPAddress.Loopback, ServerName = "PC-TESTE", PairBeginInterval = TimeSpan.Zero };
        Approver = new FixedApprover(approve);
        Pairing = new PairingManager(Options);
        Server = new RemoteControlServer(Options, Identity, Devices, Pairing, Approver, [Handler], Releaser, NullEventLog.Instance);
        Server.Start();
        Assert.Equal(ServerState.Running, Server.State);
    }

    public ServerIdentity Identity => SharedIdentity.Value;
    public ServerOptions Options { get; }
    public InMemoryDeviceStore Devices { get; } = new();
    public FixedApprover Approver { get; }
    public PairingManager Pairing { get; }
    public RecordingHandler Handler { get; } = new();
    public RecordingReleaser Releaser { get; } = new();
    public RemoteControlServer Server { get; }

    public Task<Protocol.Client.ProtocolClient> ConnectAsync(byte[]? expectedFingerprint = null) =>
        Protocol.Client.ProtocolClient.ConnectAsync("127.0.0.1", Server.BoundPort, expectedFingerprint, Timeout);

    /// <summary>Executa o fluxo completo de pareamento por código e devolve as credenciais.</summary>
    public async Task<Protocol.Client.ClientCredentials> PairAsync(string deviceName = "iPhone de teste")
    {
        await using var client = await ConnectAsync();
        await client.BeginPairingAsync(Timeout);
        var code = Pairing.Current!.Code;
        return await client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(code), deviceName, Timeout);
    }

    public async Task<Protocol.Client.ProtocolClient> ConnectAuthenticatedAsync(Protocol.Client.ClientCredentials credentials)
    {
        var client = await ConnectAsync(credentials.Fingerprint);
        await client.AuthenticateAsync(credentials, Timeout);
        return client;
    }

    public static async Task WaitUntilAsync(Func<bool> condition, string because)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) Assert.Fail($"Tempo esgotado: {because}");
            await Task.Delay(20);
        }
    }

    public async ValueTask DisposeAsync() => await Server.DisposeAsync();
}
