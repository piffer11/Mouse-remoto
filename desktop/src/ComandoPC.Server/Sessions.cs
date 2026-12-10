using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace ComandoPC.Server;

/// <summary>Teclas e botões que a sessão mantém pressionados, para serem soltos se ela cair.</summary>
public sealed class HeldInputTracker
{
    private readonly Lock _gate = new();
    private readonly HashSet<HeldInput> _held = [];

    public void Pressed(HeldInput input) { lock (_gate) _held.Add(input); }
    public void Released(HeldInput input) { lock (_gate) _held.Remove(input); }
    public bool IsHeld(HeldInput input) { lock (_gate) return _held.Contains(input); }
    public int Count { get { lock (_gate) return _held.Count; } }

    /// <summary>Retorna todas as entradas presas e limpa o registro.</summary>
    public IReadOnlyList<HeldInput> TakeAll()
    {
        lock (_gate)
        {
            var all = _held.ToList();
            _held.Clear();
            return all;
        }
    }
}

public sealed record SessionInfo(Guid DeviceId, string DeviceName, IPEndPoint Remote, DateTimeOffset ConnectedAt);

/// <summary>Sessões autenticadas ativas: no máximo uma por dispositivo.</summary>
public sealed class SessionRegistry
{
    private readonly ConcurrentDictionary<Guid, ClientSession> _sessions = new();

    public event Action? Changed;

    public IReadOnlyList<SessionInfo> Snapshot =>
        _sessions.Values.Select(s => new SessionInfo(s.DeviceId, s.DeviceName, s.Remote, s.ConnectedAt)).ToList();

    public int Count => _sessions.Count;

    /// <summary>Registra a sessão e devolve a anterior do mesmo dispositivo, se houver (ela deve ser encerrada).</summary>
    internal ClientSession? Register(ClientSession session)
    {
        ClientSession? replaced = null;
        _sessions.AddOrUpdate(session.DeviceId, session, (_, existing) =>
        {
            replaced = existing;
            return session;
        });
        Changed?.Invoke();
        return replaced;
    }

    internal void Unregister(ClientSession session)
    {
        if (_sessions.TryRemove(new KeyValuePair<Guid, ClientSession>(session.DeviceId, session)))
            Changed?.Invoke();
    }

    internal IReadOnlyList<ClientSession> All => _sessions.Values.ToList();

    public void Close(Guid deviceId)
    {
        if (_sessions.TryGetValue(deviceId, out var session)) session.Close("closed_by_server");
    }
}

/// <summary>Limita falhas de autenticação e pedidos de pareamento por endereço IP.</summary>
public sealed class AuthRateLimiter(ServerOptions options, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly ConcurrentDictionary<IPAddress, Queue<DateTimeOffset>> _failures = new();
    private readonly ConcurrentDictionary<IPAddress, DateTimeOffset> _lastPairBegin = new();

    public void RecordFailure(IPAddress address)
    {
        var queue = _failures.GetOrAdd(address, _ => new Queue<DateTimeOffset>());
        lock (queue) queue.Enqueue(_time.GetUtcNow());
    }

    /// <summary>Segundos até poder tentar de novo; 0 se liberado.</summary>
    public int RetryAfterSeconds(IPAddress address)
    {
        if (!_failures.TryGetValue(address, out var queue)) return 0;
        lock (queue)
        {
            var now = _time.GetUtcNow();
            while (queue.Count > 0 && now - queue.Peek() > options.AuthFailureWindow) queue.Dequeue();
            if (queue.Count < options.MaxAuthFailuresPerWindow) return 0;
            return Math.Max(1, (int)Math.Ceiling((queue.Peek() + options.AuthFailureWindow - now).TotalSeconds));
        }
    }

    public bool TryBeginPairing(IPAddress address)
    {
        var now = _time.GetUtcNow();
        var allowed = true;
        _lastPairBegin.AddOrUpdate(address, now, (_, last) =>
        {
            if (now - last < options.PairBeginInterval) { allowed = false; return last; }
            return now;
        });
        return allowed;
    }
}

/// <summary>Aceita apenas endereços de rede local: o PC nunca deve ser controlado pela internet.</summary>
public static class NetworkAddressPolicy
{
    public static bool IsLocal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 10
                   || (b[0] == 172 && b[1] is >= 16 and <= 31)
                   || (b[0] == 192 && b[1] == 168)
                   || (b[0] == 169 && b[1] == 254);
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();
            return address.IsIPv6LinkLocal || (b[0] & 0xFE) == 0xFC; // fe80::/10 ou fc00::/7 (ULA)
        }

        return false;
    }
}
