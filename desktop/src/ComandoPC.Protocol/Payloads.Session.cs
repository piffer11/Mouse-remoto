namespace ComandoPC.Protocol;

// Cargas úteis do handshake, pareamento e sessão.

/// <summary>Primeira mensagem do PC. AppVersion e Os são informativos (opcionais; adicionados na v0.2).</summary>
public sealed record HelloPayload(string ServerId, string Name, int Version, string Nonce,
    string? AppVersion = null, string? Os = null) : IValidatablePayload
{
    public string? Validate() =>
        !Guid.TryParse(ServerId, out _) ? "serverId inválido"
        : string.IsNullOrWhiteSpace(Name) || Name.Length > 64 ? "nome inválido"
        : !Base64Field.HasLength(Nonce, ProtocolConstants.NonceBytes) ? "nonce inválido"
        : null;
}

public sealed record AuthPayload(string DeviceId, string Mac) : IValidatablePayload
{
    public string? Validate() =>
        !Guid.TryParse(DeviceId, out _) ? "deviceId inválido"
        : !Base64Field.HasLength(Mac, ProtocolConstants.ProofBytes) ? "mac inválido"
        : null;
}

public sealed record AuthOkPayload(string Session, string ServerName) : IValidatablePayload
{
    public string? Validate() => string.IsNullOrEmpty(Session) ? "sessão inválida" : null;
}

public sealed record AuthFailPayload(string Reason, int RetryAfterSeconds) : IValidatablePayload
{
    public string? Validate() => string.IsNullOrEmpty(Reason) ? "motivo ausente" : null;
}

/// <summary>Resposta a pair.begin: o PC exibiu o código e aguarda a digitação.</summary>
public sealed record PairReadyPayload(int ExpiresInSeconds) : IValidatablePayload
{
    public string? Validate() => ExpiresInSeconds <= 0 ? "validade inválida" : null;
}

public static class PairingMethods
{
    public const string Code = "code";
    public const string Qr = "qr";
}

public sealed record PairRequestPayload(string Method, string DeviceName, string ClientNonce, string Proof) : IValidatablePayload
{
    public string? Validate() =>
        Method is not (PairingMethods.Code or PairingMethods.Qr) ? "método inválido"
        : !TextRules.IsSafeDisplayName(DeviceName) ? "nome do dispositivo inválido"
        : !Base64Field.HasLength(ClientNonce, ProtocolConstants.NonceBytes) ? "clientNonce inválido"
        : !Base64Field.HasLength(Proof, ProtocolConstants.ProofBytes) ? "prova inválida"
        : null;
}

public sealed record PairOkPayload(string DeviceId, string DeviceSecret, string Fingerprint) : IValidatablePayload
{
    public string? Validate() =>
        !Guid.TryParse(DeviceId, out _) ? "deviceId inválido"
        : !Base64Field.HasLength(DeviceSecret, ProtocolConstants.DeviceSecretBytes) ? "segredo inválido"
        : string.IsNullOrEmpty(Fingerprint) ? "fingerprint ausente"
        : null;
}

public sealed record ErrorPayload(string Code, long RefId) : IValidatablePayload
{
    public string? Validate() => string.IsNullOrEmpty(Code) ? "código ausente" : null;
}

internal static class Base64Field
{
    public static bool HasLength(string? value, int expectedBytes)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 128) return false;
        Span<byte> buffer = stackalloc byte[96];
        return Convert.TryFromBase64String(value, buffer, out var written) && written == expectedBytes;
    }
}

public static class TextRules
{
    /// <summary>Nome exibível: 1–64 caracteres, sem caracteres de controle.</summary>
    public static bool IsSafeDisplayName(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 64 && !value.Any(char.IsControl);
}
