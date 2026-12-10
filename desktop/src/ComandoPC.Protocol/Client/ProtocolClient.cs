using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading.Channels;

namespace ComandoPC.Protocol.Client;

/// <summary>Credenciais que o "celular" guarda após o pareamento (no iOS, ficam no Keychain).</summary>
public sealed record ClientCredentials(Guid ServerId, string ServerName, byte[] Fingerprint, Guid DeviceId, byte[] DeviceSecret);

public sealed class RemoteRejectedException(string reason, int retryAfterSeconds)
    : Exception($"recusado pelo PC: {reason}" + (retryAfterSeconds > 0 ? $" (aguarde {retryAfterSeconds}s)" : ""))
{
    public string Reason { get; } = reason;
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

/// <summary>
/// Implementação de referência do lado cliente do protocolo. É usada pelo cliente de teste e pelos testes
/// automatizados e serve de modelo para o ConnectionManager do iOS.
/// </summary>
public sealed class ProtocolClient : IAsyncDisposable
{
    private readonly Channel<Envelope> _inbox = Channel.CreateUnbounded<Envelope>();
    private readonly ConcurrentDictionary<long, TaskCompletionSource> _pendingPings = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private TcpClient? _tcp;
    private SslStream? _ssl;
    private Task? _receiveLoop;
    private Task? _heartbeatLoop;
    private long _nextId;

    private ProtocolClient() { }

    public byte[] ServerFingerprint { get; private set; } = [];
    public HelloPayload Hello { get; private set; } = null!;
    public Exception? DisconnectReason { get; private set; }
    public bool IsConnected => _receiveLoop is { IsCompleted: false };

    /// <summary>Conecta via TLS. Com <paramref name="expectedFingerprint"/>, recusa qualquer outro certificado (pinning).</summary>
    public static async Task<ProtocolClient> ConnectAsync(string host, int port, byte[]? expectedFingerprint,
        TimeSpan timeout, CancellationToken ct = default)
    {
        var client = new ProtocolClient();
        try
        {
            await client.ConnectCoreAsync(host, port, expectedFingerprint, timeout, ct).ConfigureAwait(false);
            return client;
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task ConnectCoreAsync(string host, int port, byte[]? expectedFingerprint, TimeSpan timeout, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        _tcp = new TcpClient { NoDelay = true };
        await _tcp.ConnectAsync(host, port, timeoutCts.Token).ConfigureAwait(false);

        byte[]? seen = null;
        _ssl = new SslStream(_tcp.GetStream(), leaveInnerStreamOpen: false, (_, certificate, _, _) =>
        {
            if (certificate is null) return false;
            seen = Proofs.Fingerprint(certificate.GetRawCertData());
            return expectedFingerprint is null || Proofs.Matches(expectedFingerprint, seen);
        });
        await _ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = ProtocolConstants.TlsTargetHost,
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
        }, timeoutCts.Token).ConfigureAwait(false);
        ServerFingerprint = seen ?? throw new AuthenticationException("certificado ausente");

        _receiveLoop = Task.Run(ReceiveLoopAsync);
        var hello = await ReceiveAsync(timeout, ct).ConfigureAwait(false);
        if (hello.T != MessageTypes.Hello) throw new ProtocolException(ErrorCodes.Malformed, $"esperado hello, recebido {hello.T}");
        Hello = ProtocolJson.GetPayload<HelloPayload>(hello);
    }

    /// <summary>Pede ao PC que exiba o código de pareamento (passos 6–7 do fluxo).</summary>
    public async Task<PairReadyPayload> BeginPairingAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        await SendAsync(MessageTypes.PairBegin, ct).ConfigureAwait(false);
        var reply = await ReceiveAsync(timeout, ct).ConfigureAwait(false);
        ThrowIfRejected(reply);
        return reply.T == MessageTypes.PairReady
            ? ProtocolJson.GetPayload<PairReadyPayload>(reply)
            : throw new ProtocolException(ErrorCodes.Malformed, $"resposta inesperada {reply.T}");
    }

    /// <summary>Pareia com o código (ou segredo do QR) e devolve as credenciais permanentes.</summary>
    public async Task<ClientCredentials> PairAsync(string method, byte[] key, string deviceName, TimeSpan timeout, CancellationToken ct = default)
    {
        var clientNonce = RandomNumberGenerator.GetBytes(ProtocolConstants.NonceBytes);
        var proof = Proofs.Pairing(key, ServerFingerprint, Convert.FromBase64String(Hello.Nonce), clientNonce);
        await SendAsync(MessageTypes.PairRequest, new PairRequestPayload(method, deviceName,
            Convert.ToBase64String(clientNonce), Convert.ToBase64String(proof)), ct).ConfigureAwait(false);

        var reply = await ReceiveAsync(timeout, ct).ConfigureAwait(false);
        ThrowIfRejected(reply);
        if (reply.T != MessageTypes.PairOk) throw new ProtocolException(ErrorCodes.Malformed, $"resposta inesperada {reply.T}");
        var ok = ProtocolJson.GetPayload<PairOkPayload>(reply);

        var authOk = await ReceiveAsync(timeout, ct).ConfigureAwait(false);
        ThrowIfRejected(authOk);

        return new ClientCredentials(Guid.Parse(Hello.ServerId), Hello.Name, ServerFingerprint,
            Guid.Parse(ok.DeviceId), Convert.FromBase64String(ok.DeviceSecret));
    }

    /// <summary>Autentica um dispositivo já pareado (conexões futuras, sem código).</summary>
    public async Task<AuthOkPayload> AuthenticateAsync(ClientCredentials credentials, TimeSpan timeout, CancellationToken ct = default)
    {
        var mac = Proofs.Auth(credentials.DeviceSecret, ServerFingerprint, Convert.FromBase64String(Hello.Nonce));
        await SendAsync(MessageTypes.Auth, new AuthPayload(credentials.DeviceId.ToString(), Convert.ToBase64String(mac)), ct)
            .ConfigureAwait(false);
        var reply = await ReceiveAsync(timeout, ct).ConfigureAwait(false);
        ThrowIfRejected(reply);
        return reply.T == MessageTypes.AuthOk
            ? ProtocolJson.GetPayload<AuthOkPayload>(reply)
            : throw new ProtocolException(ErrorCodes.Malformed, $"resposta inesperada {reply.T}");
    }

    public Task<long> SendAsync(string type, CancellationToken ct = default) => SendAsync<object>(type, null, ct);

    public async Task<long> SendAsync<T>(string type, T? payload, CancellationToken ct = default)
    {
        var id = Interlocked.Increment(ref _nextId);
        var bytes = ProtocolJson.Serialize(id, type, payload);
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await FrameCodec.WriteAsync(_ssl ?? throw new InvalidOperationException("não conectado"), bytes, ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
        return id;
    }

    /// <summary>Envia bytes arbitrários como quadro (usado em testes de mensagens malformadas).</summary>
    public async Task SendRawFrameAsync(byte[] body, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try { await FrameCodec.WriteAsync(_ssl!, body, ct).ConfigureAwait(false); }
        finally { _writeLock.Release(); }
    }

    /// <summary>Envia ping e mede o tempo até o pong.</summary>
    public async Task<TimeSpan> PingAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var id = Interlocked.Increment(ref _nextId);
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingPings[id] = tcs;
        try
        {
            await _writeLock.WaitAsync(ct).ConfigureAwait(false);
            try { await FrameCodec.WriteAsync(_ssl!, ProtocolJson.Serialize(id, MessageTypes.Ping), ct).ConfigureAwait(false); }
            finally { _writeLock.Release(); }
            await tcs.Task.WaitAsync(timeout, ct).ConfigureAwait(false);
            return System.Diagnostics.Stopwatch.GetElapsedTime(started);
        }
        finally
        {
            _pendingPings.TryRemove(id, out _);
        }
    }

    /// <summary>Mantém a sessão viva com pings periódicos, como o app faz.</summary>
    public void StartHeartbeat(TimeSpan interval)
    {
        _heartbeatLoop ??= Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(interval);
            try
            {
                while (await timer.WaitForNextTickAsync(_lifetime.Token).ConfigureAwait(false))
                    await PingAsync(interval * 2, _lifetime.Token).ConfigureAwait(false);
            }
            catch (Exception) { /* a desconexão é tratada pelo loop de recepção */ }
        });
    }

    /// <summary>Próxima mensagem recebida (exceto pongs, que são consumidos por <see cref="PingAsync"/>).</summary>
    public async Task<Envelope> ReceiveAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        try
        {
            return await _inbox.Reader.ReadAsync(ct).AsTask().WaitAsync(timeout, ct).ConfigureAwait(false);
        }
        catch (ChannelClosedException)
        {
            throw new IOException("conexão encerrada pelo PC", DisconnectReason);
        }
    }

    /// <summary>Interrompe a conexão sem despedida, simulando uma queda de rede.</summary>
    public void Abort()
    {
        _lifetime.Cancel();
        _tcp?.Client.Close(0);
    }

    private async Task ReceiveLoopAsync()
    {
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadAsync(_ssl!, _lifetime.Token).ConfigureAwait(false);
                if (frame is null) break;
                var envelope = ProtocolJson.ParseEnvelope(frame);
                if (envelope.T == MessageTypes.Pong && _pendingPings.TryGetValue(envelope.Id, out var tcs))
                {
                    tcs.TrySetResult();
                    continue;
                }
                await _inbox.Writer.WriteAsync(envelope, _lifetime.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            DisconnectReason = ex;
        }
        catch (OperationCanceledException) { }
        finally
        {
            _inbox.Writer.TryComplete();
            foreach (var pending in _pendingPings.Values) pending.TrySetCanceled();
        }
    }

    private static void ThrowIfRejected(Envelope reply)
    {
        if (reply.T == MessageTypes.AuthFail)
        {
            var fail = ProtocolJson.GetPayload<AuthFailPayload>(reply);
            throw new RemoteRejectedException(fail.Reason, fail.RetryAfterSeconds);
        }
        if (reply.T == MessageTypes.Error)
        {
            var error = ProtocolJson.GetPayload<ErrorPayload>(reply);
            throw new ProtocolException(error.Code);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_ssl is not null && IsConnected && !_lifetime.IsCancellationRequested)
        {
            try { await SendAsync(MessageTypes.Bye).WaitAsync(TimeSpan.FromSeconds(1)).ConfigureAwait(false); }
            catch (Exception) { /* melhor esforço */ }
        }
        _lifetime.Cancel();
        _ssl?.Dispose();
        _tcp?.Dispose();
        if (_receiveLoop is not null) await _receiveLoop.ConfigureAwait(false);
        if (_heartbeatLoop is not null) await _heartbeatLoop.ConfigureAwait(false);
        _lifetime.Dispose();
        _writeLock.Dispose();
    }
}
