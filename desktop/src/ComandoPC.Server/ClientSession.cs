using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using ComandoPC.Protocol;

namespace ComandoPC.Server;

/// <summary>Dependências compartilhadas por todas as sessões.</summary>
internal sealed record SessionDependencies(
    ServerOptions Options,
    IServerIdentity Identity,
    SslStreamCertificateContext CertificateContext,
    IDeviceStore Devices,
    PairingManager Pairing,
    IPairingApprover Approver,
    CommandRouter Router,
    SessionRegistry Registry,
    IHeldInputReleaser Releaser,
    AuthRateLimiter RateLimiter,
    IEventLog Log,
    TimeProvider Time);

/// <summary>
/// Uma conexão de um celular: TLS → hello → autenticação ou pareamento → laço de comandos.
/// Ao terminar por qualquer motivo, solta todas as teclas e botões que a sessão mantinha pressionados.
/// </summary>
internal sealed class ClientSession : ISessionContext
{
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(5);

    private readonly TcpClient _tcp;
    private readonly SessionDependencies _deps;
    private readonly CancellationTokenSource _cts;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private SslStream? _ssl;
    private long _lastReceived;
    private long _lastCommand;
    private long _nextServerId;
    private string _closeReason = "ended";

    public ClientSession(TcpClient tcp, SessionDependencies deps, CancellationToken serverToken)
    {
        _tcp = tcp;
        _deps = deps;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
        Remote = (IPEndPoint)tcp.Client.RemoteEndPoint!;
        ConnectedAt = deps.Time.GetUtcNow();
        _cts.Token.Register(() => { try { _tcp.Client.Close(0); } catch (ObjectDisposedException) { } });
    }

    public Guid DeviceId { get; private set; }
    public string DeviceName { get; private set; } = "";
    public IPEndPoint Remote { get; }
    public DateTimeOffset ConnectedAt { get; }
    public HeldInputTracker HeldInputs { get; } = new();

    private IPAddress RemoteAddress => Remote.Address.IsIPv4MappedToIPv6 ? Remote.Address.MapToIPv4() : Remote.Address;

    public void Close(string reason)
    {
        _closeReason = reason;
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
    }

    public async Task RunAsync()
    {
        var authenticated = false;
        try
        {
            _ssl = new SslStream(_tcp.GetStream(), leaveInnerStreamOpen: false);
            using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token))
            {
                handshake.CancelAfter(_deps.Options.HandshakeTimeout);
                await _ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificateContext = _deps.CertificateContext,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    ClientCertificateRequired = false,
                }, handshake.Token).ConfigureAwait(false);
            }

            var nonce = RandomNumberGenerator.GetBytes(ProtocolConstants.NonceBytes);
            await SendAsync(MessageTypes.Hello, new HelloPayload(_deps.Identity.ServerId.ToString(), _deps.Options.ServerName,
                ProtocolConstants.Version, Convert.ToBase64String(nonce), _deps.Options.AppVersion, _deps.Options.OsDescription),
                _cts.Token).ConfigureAwait(false);

            authenticated = await AuthenticateOrPairAsync(nonce).ConfigureAwait(false);
            if (!authenticated) return;

            var replaced = _deps.Registry.Register(this);
            replaced?.Close("replaced_by_new_connection");
            _deps.Log.Info("session.started", ("device", DeviceId), ("name", DeviceName), ("remote", Remote.ToString()));

            MarkReceived();
            MarkCommand();
            using var watchdog = new CancellationTokenSource();
            var watchdogTask = WatchdogAsync(watchdog.Token);
            try
            {
                await CommandLoopAsync().ConfigureAwait(false);
            }
            finally
            {
                await watchdog.CancelAsync().ConfigureAwait(false);
                await watchdogTask.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (ProtocolException ex)
        {
            _closeReason = ex.Code;
            _deps.Log.Warn("session.protocol_error", ("remote", Remote.ToString()), ("code", ex.Code));
            await TrySendAsync(MessageTypes.Error, new ErrorPayload(ex.Code, 0)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or AuthenticationException or SocketException or ObjectDisposedException)
        {
            _closeReason = "connection_lost";
            _deps.Log.Write(LogLevel.Debug, "session.io", new Dictionary<string, object?> { ["remote"] = Remote.ToString() }, ex);
        }
        catch (Exception ex)
        {
            _closeReason = "internal_error";
            _deps.Log.Error("session.failed", ex, ("remote", Remote.ToString()));
        }
        finally
        {
            ReleaseHeldInputs("session_end");
            if (authenticated)
            {
                _deps.Registry.Unregister(this);
                _deps.Log.Info("session.ended", ("device", DeviceId), ("reason", _closeReason));
            }
            _ssl?.Dispose();
            _tcp.Dispose();
            _cts.Dispose();
        }
    }

    // ---------- Autenticação e pareamento ----------

    private async Task<bool> AuthenticateOrPairAsync(byte[] nonce)
    {
        var first = await ReadEnvelopeAsync(_deps.Options.HandshakeTimeout).ConfigureAwait(false);
        if (first is null) return false;

        if (first.T == MessageTypes.PairBegin)
        {
            if (!await BeginPairingAsync().ConfigureAwait(false)) return false;
            first = await ReadEnvelopeAsync(_deps.Options.PairingInputTimeout).ConfigureAwait(false);
            if (first is null) return false;
        }

        switch (first.T)
        {
            case MessageTypes.Auth:
                return await HandleAuthAsync(first, nonce).ConfigureAwait(false);
            case MessageTypes.PairRequest:
                // Código incorreto (com tentativas restantes) não derruba a conexão: o usuário pode redigitar.
                while (true)
                {
                    var result = await HandlePairRequestAsync(first, nonce).ConfigureAwait(false);
                    if (result != PairResult.Retry) return result == PairResult.Accepted;
                    first = await ReadEnvelopeAsync(_deps.Options.PairingInputTimeout).ConfigureAwait(false);
                    if (first is null || first.T != MessageTypes.PairRequest) return false;
                }
            default:
                await SendAsync(MessageTypes.Error, new ErrorPayload(ErrorCodes.Unauthorized, first.Id), _cts.Token).ConfigureAwait(false);
                _deps.Log.Warn("auth.unexpected_message", ("remote", Remote.ToString()), ("type", first.T));
                return false;
        }
    }

    private async Task<bool> BeginPairingAsync()
    {
        if (!_deps.RateLimiter.TryBeginPairing(RemoteAddress))
            return await FailAsync(ErrorCodes.RateLimited, (int)Math.Ceiling(_deps.Options.PairBeginInterval.TotalSeconds)).ConfigureAwait(false);

        var code = _deps.Pairing.EnsureActiveCode();
        if (code is null)
            return await FailAsync(ErrorCodes.TooManyAttempts, (int)Math.Ceiling(_deps.Pairing.CooldownRemaining.TotalSeconds)).ConfigureAwait(false);

        _deps.Log.Info("pairing.requested", ("remote", Remote.ToString()));
        _deps.Pairing.NotifyPairingRequested(RemoteAddress);
        var expiresIn = Math.Max(1, (int)(code.ExpiresAt - _deps.Time.GetUtcNow()).TotalSeconds);
        await SendAsync(MessageTypes.PairReady, new PairReadyPayload(expiresIn), _cts.Token).ConfigureAwait(false);
        return true;
    }

    private async Task<bool> HandleAuthAsync(Envelope envelope, byte[] nonce)
    {
        var retryAfter = _deps.RateLimiter.RetryAfterSeconds(RemoteAddress);
        if (retryAfter > 0) return await FailAsync(ErrorCodes.RateLimited, retryAfter).ConfigureAwait(false);

        var payload = ProtocolJson.GetPayload<AuthPayload>(envelope);
        var device = _deps.Devices.Find(Guid.Parse(payload.DeviceId));
        if (device is null)
        {
            _deps.RateLimiter.RecordFailure(RemoteAddress);
            _deps.Log.Warn("auth.unknown_device", ("remote", Remote.ToString()), ("device", payload.DeviceId));
            return await FailAsync(ErrorCodes.UnknownDevice).ConfigureAwait(false);
        }

        var expected = Proofs.Auth(device.Secret, _deps.Identity.Fingerprint, nonce);
        if (!Proofs.Matches(expected, Convert.FromBase64String(payload.Mac)))
        {
            _deps.RateLimiter.RecordFailure(RemoteAddress);
            _deps.Log.Warn("auth.invalid_credentials", ("remote", Remote.ToString()), ("device", device.DeviceId));
            return await FailAsync(ErrorCodes.InvalidCredentials).ConfigureAwait(false);
        }

        return await AcceptAsync(device).ConfigureAwait(false);
    }

    private enum PairResult { Accepted, Retry, Rejected }

    private async Task<PairResult> HandlePairRequestAsync(Envelope envelope, byte[] nonce)
    {
        var retryAfter = _deps.RateLimiter.RetryAfterSeconds(RemoteAddress);
        if (retryAfter > 0)
        {
            await FailAsync(ErrorCodes.RateLimited, retryAfter).ConfigureAwait(false);
            return PairResult.Rejected;
        }

        var payload = ProtocolJson.GetPayload<PairRequestPayload>(envelope);
        var verification = _deps.Pairing.Verify(payload.Method, Convert.FromBase64String(payload.Proof),
            _deps.Identity.Fingerprint, nonce, Convert.FromBase64String(payload.ClientNonce));

        if (verification.Outcome != PairingOutcome.Success)
        {
            _deps.RateLimiter.RecordFailure(RemoteAddress);
            _deps.Log.Warn("pairing.failed", ("remote", Remote.ToString()), ("outcome", verification.Outcome.ToString()));
            var reason = verification.Outcome switch
            {
                PairingOutcome.NoActiveCode => ErrorCodes.NoActiveCode,
                PairingOutcome.Expired => ErrorCodes.CodeExpired,
                PairingOutcome.TooManyAttempts or PairingOutcome.CoolingDown => ErrorCodes.TooManyAttempts,
                _ => ErrorCodes.InvalidCode,
            };
            if (verification.Outcome == PairingOutcome.Invalid)
            {
                await SendAsync(MessageTypes.AuthFail, new AuthFailPayload(reason, 0), _cts.Token).ConfigureAwait(false);
                return PairResult.Retry;
            }
            await FailAsync(reason, verification.RetryAfterSeconds).ConfigureAwait(false);
            return PairResult.Rejected;
        }

        bool approved;
        using (var approval = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token))
        {
            approval.CancelAfter(_deps.Options.ApprovalTimeout);
            try
            {
                approved = await _deps.Approver.ApproveAsync(payload.DeviceName, RemoteAddress, approval.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!_cts.IsCancellationRequested)
            {
                approved = false;
            }
        }
        if (!approved)
        {
            _deps.Log.Warn("pairing.denied", ("remote", Remote.ToString()), ("name", payload.DeviceName));
            await FailAsync(ErrorCodes.Denied).ConfigureAwait(false);
            return PairResult.Rejected;
        }

        var device = new DeviceRecord(Guid.NewGuid(), payload.DeviceName.Trim(),
            RandomNumberGenerator.GetBytes(ProtocolConstants.DeviceSecretBytes), _deps.Time.GetUtcNow(), null);
        _deps.Devices.Add(device);
        _deps.Log.Info("pairing.completed", ("device", device.DeviceId), ("name", device.Name), ("remote", Remote.ToString()));

        await SendAsync(MessageTypes.PairOk, new PairOkPayload(device.DeviceId.ToString(), Convert.ToBase64String(device.Secret),
            Proofs.FormatFingerprint(_deps.Identity.Fingerprint)), _cts.Token).ConfigureAwait(false);
        await AcceptAsync(device).ConfigureAwait(false);
        return PairResult.Accepted;
    }

    private async Task<bool> AcceptAsync(DeviceRecord device)
    {
        DeviceId = device.DeviceId;
        DeviceName = device.Name;
        _deps.Devices.MarkSeen(device.DeviceId, _deps.Time.GetUtcNow());
        var session = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        await SendAsync(MessageTypes.AuthOk, new AuthOkPayload(session, _deps.Options.ServerName), _cts.Token).ConfigureAwait(false);
        return true;
    }

    private async Task<bool> FailAsync(string reason, int retryAfterSeconds = 0)
    {
        _closeReason = reason;
        await SendAsync(MessageTypes.AuthFail, new AuthFailPayload(reason, retryAfterSeconds), _cts.Token).ConfigureAwait(false);
        return false;
    }

    // ---------- Laço de comandos ----------

    private async Task CommandLoopAsync()
    {
        while (true)
        {
            var envelope = await ReadEnvelopeAsync(null).ConfigureAwait(false);
            if (envelope is null) { _closeReason = "client_closed"; return; }

            switch (envelope.T)
            {
                case MessageTypes.Ping:
                    await SendFrameAsync(ProtocolJson.Serialize(envelope.Id, MessageTypes.Pong), _cts.Token).ConfigureAwait(false);
                    continue;
                case MessageTypes.Bye:
                    _closeReason = "client_bye";
                    return;
            }

            if (!_deps.Router.TryGetHandler(envelope.T, out var handler))
            {
                await SendAsync(MessageTypes.Error, new ErrorPayload(ErrorCodes.UnknownType, envelope.Id), _cts.Token).ConfigureAwait(false);
                continue;
            }

            MarkCommand();
            try
            {
                await handler.HandleAsync(new CommandContext(envelope, this), _cts.Token).ConfigureAwait(false);
            }
            catch (ProtocolException ex)
            {
                await SendAsync(MessageTypes.Error, new ErrorPayload(ex.Code, envelope.Id), _cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _deps.Log.Error("command.failed", ex, ("type", envelope.T));
                await SendAsync(MessageTypes.Error, new ErrorPayload(ErrorCodes.ExecutionFailed, envelope.Id), _cts.Token).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Encerra sessões ociosas e solta entradas presas há muito tempo sem comandos.</summary>
    private async Task WatchdogAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(250), _deps.Time);
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                if (_deps.Time.GetElapsedTime(Interlocked.Read(ref _lastReceived)) > _deps.Options.SessionIdleTimeout)
                {
                    _deps.Log.Warn("session.idle_timeout", ("device", DeviceId));
                    Close("idle_timeout");
                    return;
                }
                if (HeldInputs.Count > 0 &&
                    _deps.Time.GetElapsedTime(Interlocked.Read(ref _lastCommand)) > _deps.Options.HeldInputTimeout)
                {
                    ReleaseHeldInputs("held_timeout");
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void ReleaseHeldInputs(string reason)
    {
        var held = HeldInputs.TakeAll();
        if (held.Count == 0) return;
        foreach (var input in held)
        {
            try { _deps.Releaser.Release(input); }
            catch (Exception ex) { _deps.Log.Error("input.release_failed", ex, ("input", input.Name)); }
        }
        _deps.Log.Info("input.released", ("count", held.Count), ("reason", reason));
    }

    // ---------- E/S ----------

    private async Task<Envelope?> ReadEnvelopeAsync(TimeSpan? timeout)
    {
        CancellationTokenSource? timeoutCts = null;
        var token = _cts.Token;
        if (timeout is { } t)
        {
            timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            timeoutCts.CancelAfter(t);
            token = timeoutCts.Token;
        }

        try
        {
            var frame = await FrameCodec.ReadAsync(_ssl!, token).ConfigureAwait(false);
            if (frame is null) return null;
            MarkReceived();
            return ProtocolJson.ParseEnvelope(frame);
        }
        catch (OperationCanceledException) when (timeoutCts is { IsCancellationRequested: true } && !_cts.IsCancellationRequested)
        {
            _closeReason = ErrorCodes.HandshakeTimeout;
            throw new ProtocolException(ErrorCodes.HandshakeTimeout);
        }
        finally
        {
            timeoutCts?.Dispose();
        }
    }

    public Task SendAsync<T>(string type, T payload, CancellationToken ct) =>
        SendFrameAsync(ProtocolJson.Serialize(Interlocked.Increment(ref _nextServerId), type, payload), ct);

    private async Task SendFrameAsync(byte[] frame, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(WriteTimeout);
        await _writeLock.WaitAsync(timeout.Token).ConfigureAwait(false);
        try
        {
            await FrameCodec.WriteAsync(_ssl!, frame, timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task TrySendAsync<T>(string type, T payload)
    {
        if (_ssl is null || !_ssl.IsAuthenticated) return;
        try { await SendAsync(type, payload, CancellationToken.None).ConfigureAwait(false); }
        catch (Exception) { /* a conexão já pode estar fechada */ }
    }

    private void MarkReceived() => Interlocked.Exchange(ref _lastReceived, _deps.Time.GetTimestamp());
    private void MarkCommand() => Interlocked.Exchange(ref _lastCommand, _deps.Time.GetTimestamp());
}
