using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;

namespace ComandoPC.Server;

public enum ServerState { Stopped, Running, Faulted }

/// <summary>Escuta conexões TLS na rede local e cria uma <see cref="ClientSession"/> para cada uma.</summary>
public sealed class RemoteControlServer : IAsyncDisposable
{
    private const int MaxConcurrentConnections = 16;

    private readonly ServerOptions _options;
    private readonly IDeviceStore _devices;
    private readonly IEventLog _log;
    private readonly SessionDependencies _deps;
    private readonly ConcurrentDictionary<ClientSession, Task> _connections = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    public RemoteControlServer(ServerOptions options, IServerIdentity identity, IDeviceStore devices, PairingManager pairing,
        IPairingApprover approver, IEnumerable<ICommandHandler> handlers, IHeldInputReleaser releaser, IEventLog log,
        TimeProvider? timeProvider = null)
    {
        _options = options;
        _devices = devices;
        _log = log;
        var time = timeProvider ?? TimeProvider.System;
        Sessions = new SessionRegistry();
        _deps = new SessionDependencies(options, identity, SslStreamCertificateContext.Create(identity.Certificate, null),
            devices, pairing, approver, new CommandRouter(handlers), Sessions, releaser, new AuthRateLimiter(options, time), log, time);
        _devices.Changed += CloseRevokedSessions;
    }

    public SessionRegistry Sessions { get; }
    public ServerState State { get; private set; } = ServerState.Stopped;
    public string? LastError { get; private set; }

    /// <summary>Porta efetivamente em uso (útil quando a configurada é 0, em testes).</summary>
    public int BoundPort { get; private set; }

    public event Action? StateChanged;

    public void Start()
    {
        if (State == ServerState.Running) return;
        try
        {
            _listener = _options.ListenAddress is { } address ? new TcpListener(address, _options.Port) : CreateListener(_options.Port);
            _listener.Start(backlog: 32);
            BoundPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _cts = new CancellationTokenSource();
            _acceptLoop = AcceptLoopAsync(_listener, _cts.Token);
            LastError = null;
            SetState(ServerState.Running);
            _log.Info("server.started", ("port", BoundPort));
        }
        catch (SocketException ex)
        {
            _listener?.Stop();
            _listener = null;
            LastError = ex.SocketErrorCode == SocketError.AddressAlreadyInUse
                ? $"A porta {_options.Port} já está em uso por outro programa."
                : ex.Message;
            _log.Error("server.start_failed", ex, ("port", _options.Port));
            SetState(ServerState.Faulted);
        }
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;
        await _cts.CancelAsync().ConfigureAwait(false);
        _listener?.Stop();
        if (_acceptLoop is not null) await _acceptLoop.ConfigureAwait(false);
        foreach (var session in _connections.Keys) session.Close("server_stopped");
        await Task.WhenAll(_connections.Values).ConfigureAwait(false);
        _cts.Dispose();
        _cts = null;
        _listener = null;
        SetState(ServerState.Stopped);
        _log.Info("server.stopped");
    }

    private static TcpListener CreateListener(int port)
    {
        // Dual-stack (IPv4 + IPv6) quando disponível; senão, somente IPv4.
        if (Socket.OSSupportsIPv6)
        {
            try
            {
                var dual = new TcpListener(IPAddress.IPv6Any, port);
                dual.Server.DualMode = true;
                dual.Server.NoDelay = true;
                return dual;
            }
            catch (SocketException) { }
        }
        return new TcpListener(IPAddress.Any, port);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient tcp;
            try
            {
                tcp = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex)
            {
                _log.Error("server.accept_failed", ex);
                continue;
            }

            var remote = (IPEndPoint)tcp.Client.RemoteEndPoint!;
            if (_options.LocalNetworkOnly && !NetworkAddressPolicy.IsLocal(remote.Address))
            {
                _log.Warn("server.rejected_non_local", ("remote", remote.ToString()));
                tcp.Dispose();
                continue;
            }
            if (_connections.Count >= MaxConcurrentConnections)
            {
                _log.Warn("server.too_many_connections", ("remote", remote.ToString()));
                tcp.Dispose();
                continue;
            }

            tcp.NoDelay = true;
            var session = new ClientSession(tcp, _deps, ct);
            _connections[session] = RunSessionAsync(session);
        }
    }

    private async Task RunSessionAsync(ClientSession session)
    {
        await Task.Yield();
        try { await session.RunAsync().ConfigureAwait(false); }
        finally { _connections.TryRemove(session, out _); }
    }

    /// <summary>Encerra imediatamente as sessões de dispositivos que tiveram a autorização revogada.</summary>
    private void CloseRevokedSessions()
    {
        foreach (var session in Sessions.All)
        {
            if (_devices.Find(session.DeviceId) is null)
            {
                _log.Info("session.revoked", ("device", session.DeviceId));
                session.Close("revoked");
            }
        }
    }

    private void SetState(ServerState state)
    {
        State = state;
        StateChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _devices.Changed -= CloseRevokedSessions;
        await StopAsync().ConfigureAwait(false);
    }
}
