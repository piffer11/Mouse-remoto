using System.Text.Json;
using ComandoPC.Server;

namespace ComandoPC.Platform.Windows.Storage;

/// <summary>
/// Carrega (ou cria na primeira execução) o id do servidor e o certificado TLS.
/// A chave privada só existe em disco dentro do arquivo cifrado com DPAPI.
/// </summary>
public static class PersistentServerIdentity
{
    public static ServerIdentity LoadOrCreate(string path, IEventLog log)
    {
        try
        {
            var bytes = ProtectedFile.Read(path);
            if (bytes is not null)
            {
                var dto = JsonSerializer.Deserialize<IdentityDto>(bytes)!;
                return new ServerIdentity(dto.ServerId, CertificateFactory.Load(Convert.FromBase64String(dto.Pkcs12)));
            }
        }
        catch (Exception ex)
        {
            // Sem identidade válida, os celulares já pareados não reconhecerão o PC: será preciso parear de novo.
            log.Error("identity.load_failed", ex);
            try { File.Move(path, path + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}"); } catch (IOException) { }
        }

        var serverId = Guid.NewGuid();
        var pkcs12 = CertificateFactory.CreatePkcs12(serverId);
        ProtectedFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(new IdentityDto(serverId, Convert.ToBase64String(pkcs12))));
        log.Info("identity.created", ("serverId", serverId));
        return new ServerIdentity(serverId, CertificateFactory.Load(pkcs12));
    }

    private sealed record IdentityDto(Guid ServerId, string Pkcs12);
}
