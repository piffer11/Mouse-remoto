using System.Net;
using System.Security.Cryptography.X509Certificates;
using ComandoPC.Protocol;

namespace ComandoPC.Server;

/// <summary>Identidade persistente do PC: id do servidor e certificado TLS autoassinado.</summary>
public interface IServerIdentity
{
    Guid ServerId { get; }
    X509Certificate2 Certificate { get; }
    byte[] Fingerprint { get; }
}

/// <summary>Dispositivo autorizado. O segredo nunca deve ser gravado em texto puro.</summary>
public sealed record DeviceRecord(Guid DeviceId, string Name, byte[] Secret, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt);

public interface IDeviceStore
{
    IReadOnlyList<DeviceRecord> GetAll();
    DeviceRecord? Find(Guid deviceId);
    void Add(DeviceRecord device);
    bool Remove(Guid deviceId);
    void MarkSeen(Guid deviceId, DateTimeOffset when);
    event Action? Changed;
}

/// <summary>Pergunta ao usuário do PC se um novo dispositivo pode ser autorizado.</summary>
public interface IPairingApprover
{
    Task<bool> ApproveAsync(string deviceName, IPAddress remoteAddress, CancellationToken ct);
}

/// <summary>Executor de uma família de comandos (mouse, teclado, mídia...).</summary>
public interface ICommandHandler
{
    IReadOnlyCollection<string> MessageTypes { get; }
    ValueTask HandleAsync(CommandContext context, CancellationToken ct);
}

public sealed record CommandContext(Envelope Envelope, ISessionContext Session);

/// <summary>O que um executor pode fazer com a sessão que originou o comando.</summary>
public interface ISessionContext
{
    Guid DeviceId { get; }
    string DeviceName { get; }
    HeldInputTracker HeldInputs { get; }
    Task SendAsync<T>(string type, T payload, CancellationToken ct);
}

/// <summary>Uma tecla ou botão mantido pressionado por uma sessão.</summary>
public readonly record struct HeldInput(HeldInputKind Kind, string Name);

public enum HeldInputKind { Key, MouseButton }

/// <summary>Solta, no sistema operacional, uma entrada que ficou pressionada.</summary>
public interface IHeldInputReleaser
{
    void Release(HeldInput input);
}
