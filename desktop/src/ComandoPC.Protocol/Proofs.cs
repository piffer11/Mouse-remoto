using System.Security.Cryptography;
using System.Text;

namespace ComandoPC.Protocol;

/// <summary>
/// Provas HMAC-SHA256 do pareamento e da autenticação. Formato da mensagem:
/// <c>rótulo ‖ 0x00 ‖ fingerprint ‖ serverNonce ‖ clientNonce</c>.
/// Vincular a prova ao fingerprint do certificado impede reaproveitá-la contra outro servidor.
/// </summary>
public static class Proofs
{
    private static readonly byte[] PairLabel = "comandopc-pair-v1"u8.ToArray();
    private static readonly byte[] AuthLabel = "comandopc-auth-v1"u8.ToArray();

    public static byte[] PairingKeyFromCode(string code) => Encoding.UTF8.GetBytes(code);

    public static byte[] Pairing(ReadOnlySpan<byte> key, ReadOnlySpan<byte> fingerprint,
        ReadOnlySpan<byte> serverNonce, ReadOnlySpan<byte> clientNonce) =>
        Compute(key, PairLabel, fingerprint, serverNonce, clientNonce);

    public static byte[] Auth(ReadOnlySpan<byte> deviceSecret, ReadOnlySpan<byte> fingerprint, ReadOnlySpan<byte> serverNonce) =>
        Compute(deviceSecret, AuthLabel, fingerprint, serverNonce, ReadOnlySpan<byte>.Empty);

    /// <summary>Comparação em tempo constante.</summary>
    public static bool Matches(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        CryptographicOperations.FixedTimeEquals(expected, actual);

    public static byte[] Fingerprint(ReadOnlySpan<byte> certificateDer) => SHA256.HashData(certificateDer);

    /// <summary>Formato legível: pares hexadecimais separados por ":".</summary>
    public static string FormatFingerprint(ReadOnlySpan<byte> fingerprint) =>
        string.Join(':', Convert.ToHexString(fingerprint).Chunk(2).Select(c => new string(c)));

    private static byte[] Compute(ReadOnlySpan<byte> key, ReadOnlySpan<byte> label, ReadOnlySpan<byte> fingerprint,
        ReadOnlySpan<byte> serverNonce, ReadOnlySpan<byte> clientNonce)
    {
        var message = new byte[label.Length + 1 + fingerprint.Length + serverNonce.Length + clientNonce.Length];
        var span = message.AsSpan();
        label.CopyTo(span); span = span[label.Length..];
        span[0] = 0; span = span[1..];
        fingerprint.CopyTo(span); span = span[fingerprint.Length..];
        serverNonce.CopyTo(span); span = span[serverNonce.Length..];
        clientNonce.CopyTo(span);
        return HMACSHA256.HashData(key, message);
    }
}
