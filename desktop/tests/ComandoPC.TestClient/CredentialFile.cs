using System.Text.Json;
using ComandoPC.Platform.Windows.Storage;
using ComandoPC.Protocol.Client;

namespace ComandoPC.TestClient;

/// <summary>Credenciais do cliente de teste, cifradas com DPAPI (o equivalente ao Keychain do iPhone).</summary>
internal static class CredentialFile
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComandoPC.TestClient", "credentials.dat");

    public static void Save(ClientCredentials c, string host, int port) =>
        ProtectedFile.Write(FilePath, JsonSerializer.SerializeToUtf8Bytes(new Dto(c.ServerId, c.ServerName,
            Convert.ToBase64String(c.Fingerprint), c.DeviceId, Convert.ToBase64String(c.DeviceSecret), host, port)));

    public static (ClientCredentials Credentials, string Host, int Port)? Load()
    {
        var bytes = ProtectedFile.Read(FilePath);
        if (bytes is null) return null;
        var d = JsonSerializer.Deserialize<Dto>(bytes)!;
        return (new ClientCredentials(d.ServerId, d.ServerName, Convert.FromBase64String(d.Fingerprint), d.DeviceId,
            Convert.FromBase64String(d.Secret)), d.Host, d.Port);
    }

    private sealed record Dto(Guid ServerId, string ServerName, string Fingerprint, Guid DeviceId, string Secret, string Host, int Port);
}
