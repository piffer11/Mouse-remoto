using System.Net;
using System.Security.Authentication;
using System.Text;
using ComandoPC.Protocol;
using ComandoPC.Protocol.Client;
using ComandoPC.Server;

namespace ComandoPC.Tests;

/// <summary>Testes de ponta a ponta com TLS real em loopback (sem injetar entrada no sistema).</summary>
public class ServerIntegrationTests
{
    private static readonly TimeSpan Timeout = ServerFixture.Timeout;

    [Fact]
    public async Task First_pairing_with_code_then_reconnect_without_code()
    {
        await using var fx = new ServerFixture();
        var pairingRequests = 0;
        fx.Pairing.PairingRequested += _ => Interlocked.Increment(ref pairingRequests);

        var credentials = await fx.PairAsync("iPhone 11");

        Assert.Equal(1, pairingRequests);
        Assert.Equal(1, fx.Approver.Calls);
        var device = Assert.Single(fx.Devices.GetAll());
        Assert.Equal("iPhone 11", device.Name);
        Assert.Equal(device.DeviceId, credentials.DeviceId);
        Assert.Equal(fx.Identity.Fingerprint, credentials.Fingerprint);
        Assert.Null(fx.Pairing.Current); // o código foi consumido

        await using var client = await fx.ConnectAuthenticatedAsync(credentials);
        Assert.True((await client.PingAsync(Timeout)) < Timeout);
        await ServerFixture.WaitUntilAsync(() => fx.Server.Sessions.Count == 1, "sessão registrada");
    }

    [Fact]
    public async Task Wrong_code_is_rejected_and_attempts_are_limited()
    {
        await using var fx = new ServerFixture();
        var info = fx.Pairing.EnsureActiveCode()!;
        var wrong = info.Code == "000000" ? "000001" : "000000";

        string? lastReason = null;
        for (var i = 0; i < 5; i++)
        {
            await using var client = await fx.ConnectAsync();
            var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() =>
                client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(wrong), "intruso", Timeout));
            lastReason = ex.Reason;
        }

        Assert.Equal(ErrorCodes.TooManyAttempts, lastReason);
        Assert.Empty(fx.Devices.GetAll());
        Assert.Null(fx.Pairing.Current);
        Assert.Equal(0, fx.Approver.Calls);
    }

    [Fact]
    public async Task Wrong_code_can_be_retyped_on_the_same_connection()
    {
        await using var fx = new ServerFixture();
        var info = fx.Pairing.EnsureActiveCode()!;
        var wrong = info.Code == "000000" ? "000001" : "000000";

        await using var client = await fx.ConnectAsync();
        var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() =>
            client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(wrong), "iPhone", Timeout));
        Assert.Equal(ErrorCodes.InvalidCode, ex.Reason);

        var credentials = await client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(info.Code), "iPhone", Timeout);
        Assert.Single(fx.Devices.GetAll());
        Assert.Equal(credentials.DeviceId, fx.Devices.GetAll()[0].DeviceId);
    }

    [Fact]
    public async Task Pairing_without_active_code_is_rejected()
    {
        await using var fx = new ServerFixture();
        await using var client = await fx.ConnectAsync();
        var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() =>
            client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode("123456"), "x", Timeout));
        Assert.Equal(ErrorCodes.NoActiveCode, ex.Reason);
    }

    [Fact]
    public async Task Pairing_denied_on_pc_does_not_authorize_device()
    {
        await using var fx = new ServerFixture(approve: false);
        var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() => fx.PairAsync());
        Assert.Equal(ErrorCodes.Denied, ex.Reason);
        Assert.Empty(fx.Devices.GetAll());
    }

    [Fact]
    public async Task Qr_pairing_uses_secret_and_pinned_fingerprint()
    {
        await using var fx = new ServerFixture();
        var info = fx.Pairing.EnsureActiveCode()!;
        await using var client = await fx.ConnectAsync(fx.Identity.Fingerprint);
        var credentials = await client.PairAsync(PairingMethods.Qr, info.QrSecret, "iPhone QR", Timeout);
        Assert.NotNull(fx.Devices.Find(credentials.DeviceId));
    }

    [Fact]
    public async Task Unknown_device_and_wrong_secret_are_rejected()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();

        await using (var c1 = await fx.ConnectAsync())
        {
            var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() =>
                c1.AuthenticateAsync(credentials with { DeviceId = Guid.NewGuid() }, Timeout));
            Assert.Equal(ErrorCodes.UnknownDevice, ex.Reason);
        }

        await using (var c2 = await fx.ConnectAsync())
        {
            var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() =>
                c2.AuthenticateAsync(credentials with { DeviceSecret = new byte[32] }, Timeout));
            Assert.Equal(ErrorCodes.InvalidCredentials, ex.Reason);
        }
    }

    [Fact]
    public async Task Repeated_auth_failures_are_rate_limited()
    {
        await using var fx = new ServerFixture(new ServerOptions { MaxAuthFailuresPerWindow = 3 });
        var fake = new ClientCredentials(Guid.Empty, "", [], Guid.NewGuid(), new byte[32]);

        string? reason = null;
        for (var i = 0; i < 4; i++)
        {
            await using var client = await fx.ConnectAsync();
            reason = (await Assert.ThrowsAsync<RemoteRejectedException>(() => client.AuthenticateAsync(fake, Timeout))).Reason;
        }
        Assert.Equal(ErrorCodes.RateLimited, reason);
    }

    [Fact]
    public async Task Commands_before_authentication_are_refused()
    {
        await using var fx = new ServerFixture();
        await using var client = await fx.ConnectAsync();
        await client.SendAsync(MessageTypes.MouseMove, new MouseMovePayload(10, 10));

        var reply = await client.ReceiveAsync(Timeout);
        Assert.Equal(MessageTypes.Error, reply.T);
        Assert.Equal(ErrorCodes.Unauthorized, ProtocolJson.GetPayload<ErrorPayload>(reply).Code);
        await Assert.ThrowsAsync<IOException>(() => client.ReceiveAsync(Timeout)); // conexão encerrada
        Assert.Empty(fx.Handler.Received);
    }

    [Fact]
    public async Task Pinned_client_refuses_a_different_certificate()
    {
        await using var fx = new ServerFixture();
        var otherFingerprint = new byte[32];
        await Assert.ThrowsAsync<AuthenticationException>(() => fx.ConnectAsync(otherFingerprint));
    }

    [Fact]
    public async Task Authenticated_commands_reach_handler_and_bad_ones_get_errors()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);

        await client.SendAsync(MessageTypes.MouseMove, new MouseMovePayload(3, -4));
        await ServerFixture.WaitUntilAsync(() => fx.Handler.Received.Count == 1, "comando entregue");

        var unknownId = await client.SendAsync("power.format_disk", new { });
        var unknown = await client.ReceiveAsync(Timeout);
        Assert.Equal(ErrorCodes.UnknownType, ProtocolJson.GetPayload<ErrorPayload>(unknown).Code);
        Assert.Equal(unknownId, ProtocolJson.GetPayload<ErrorPayload>(unknown).RefId);

        await client.SendAsync(MessageTypes.MouseMove, new MouseMovePayload(1e7, 0));
        var invalid = await client.ReceiveAsync(Timeout);
        Assert.Equal(ErrorCodes.InvalidPayload, ProtocolJson.GetPayload<ErrorPayload>(invalid).Code);

        // A sessão continua viva depois de mensagens inválidas.
        await client.PingAsync(Timeout);
    }

    [Fact]
    public async Task Malformed_frame_closes_the_session()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);

        await client.SendRawFrameAsync(Encoding.UTF8.GetBytes("{isto não é json"));
        var reply = await client.ReceiveAsync(Timeout);
        Assert.Equal(ErrorCodes.Malformed, ProtocolJson.GetPayload<ErrorPayload>(reply).Code);
        await ServerFixture.WaitUntilAsync(() => fx.Server.Sessions.Count == 0, "sessão encerrada");
    }

    [Fact]
    public async Task Held_keys_are_released_when_connection_drops()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();
        var client = await fx.ConnectAuthenticatedAsync(credentials);

        await client.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Ctrl));
        await client.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Shift));
        await ServerFixture.WaitUntilAsync(() => fx.Handler.Received.Count == 2, "teclas pressionadas");

        client.Abort(); // queda de rede no meio de uma combinação
        await client.DisposeAsync();

        await ServerFixture.WaitUntilAsync(() => fx.Releaser.Released.Count == 2, "teclas soltas");
        Assert.Contains(new HeldInput(HeldInputKind.Key, KeyNames.Ctrl), fx.Releaser.Released);
        Assert.Contains(new HeldInput(HeldInputKind.Key, KeyNames.Shift), fx.Releaser.Released);
    }

    [Fact]
    public async Task Idle_session_times_out_and_releases_keys()
    {
        await using var fx = new ServerFixture(new ServerOptions { SessionIdleTimeout = TimeSpan.FromSeconds(1) });
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);
        await client.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Alt));

        // Sem heartbeat: o servidor deve encerrar sozinho.
        await ServerFixture.WaitUntilAsync(() => fx.Server.Sessions.Count == 0, "sessão ociosa encerrada");
        await ServerFixture.WaitUntilAsync(() => fx.Releaser.Released.Count == 1, "Alt solto");
    }

    [Fact]
    public async Task Heartbeat_keeps_session_alive()
    {
        await using var fx = new ServerFixture(new ServerOptions { SessionIdleTimeout = TimeSpan.FromSeconds(1) });
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);
        client.StartHeartbeat(TimeSpan.FromMilliseconds(250));

        await Task.Delay(TimeSpan.FromSeconds(2.5));
        Assert.Equal(1, fx.Server.Sessions.Count);
        Assert.True(client.IsConnected);
    }

    [Fact]
    public async Task Held_keys_released_after_inactivity_even_if_connected()
    {
        await using var fx = new ServerFixture(new ServerOptions { HeldInputTimeout = TimeSpan.FromSeconds(1) });
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);
        client.StartHeartbeat(TimeSpan.FromMilliseconds(250));
        await client.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Win));

        await ServerFixture.WaitUntilAsync(() => fx.Releaser.Released.Count == 1, "Win solto por inatividade");
        Assert.Equal(1, fx.Server.Sessions.Count);
    }

    [Fact]
    public async Task Revoking_device_closes_its_session_and_blocks_reconnection()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();
        await using var client = await fx.ConnectAuthenticatedAsync(credentials);
        await ServerFixture.WaitUntilAsync(() => fx.Server.Sessions.Count == 1, "sessão ativa");

        fx.Devices.Remove(credentials.DeviceId);

        await ServerFixture.WaitUntilAsync(() => fx.Server.Sessions.Count == 0, "sessão revogada encerrada");
        await using var again = await fx.ConnectAsync(credentials.Fingerprint);
        var ex = await Assert.ThrowsAsync<RemoteRejectedException>(() => again.AuthenticateAsync(credentials, Timeout));
        Assert.Equal(ErrorCodes.UnknownDevice, ex.Reason);
    }

    [Fact]
    public async Task New_connection_from_same_device_replaces_old_one()
    {
        await using var fx = new ServerFixture();
        var credentials = await fx.PairAsync();
        await using var first = await fx.ConnectAuthenticatedAsync(credentials);
        await using var second = await fx.ConnectAuthenticatedAsync(credentials);

        await Assert.ThrowsAsync<IOException>(() => first.ReceiveAsync(Timeout));
        await second.PingAsync(Timeout);
        Assert.Equal(1, fx.Server.Sessions.Count);
    }

    [Fact]
    public void Only_local_network_addresses_are_accepted()
    {
        Assert.True(NetworkAddressPolicy.IsLocal(IPAddress.Parse("192.168.0.10")));
        Assert.True(NetworkAddressPolicy.IsLocal(IPAddress.Parse("10.1.2.3")));
        Assert.True(NetworkAddressPolicy.IsLocal(IPAddress.Parse("172.20.0.5")));
        Assert.True(NetworkAddressPolicy.IsLocal(IPAddress.Parse("fe80::1")));
        Assert.True(NetworkAddressPolicy.IsLocal(IPAddress.Parse("::ffff:192.168.1.4")));
        Assert.False(NetworkAddressPolicy.IsLocal(IPAddress.Parse("8.8.8.8")));
        Assert.False(NetworkAddressPolicy.IsLocal(IPAddress.Parse("172.32.0.1")));
        Assert.False(NetworkAddressPolicy.IsLocal(IPAddress.Parse("2001:4860::8888")));
    }
}
