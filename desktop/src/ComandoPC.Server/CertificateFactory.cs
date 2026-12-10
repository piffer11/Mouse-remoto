using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ComandoPC.Server;

/// <summary>Gera o certificado TLS autoassinado do PC (ECDSA P-256, validade de 10 anos).</summary>
public static class CertificateFactory
{
    /// <summary>Retorna o certificado com chave privada no formato PKCS#12 (para ser protegido e persistido).</summary>
    public static byte[] CreatePkcs12(Guid serverId)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN=ComandoPC {serverId}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid("1.3.6.1.5.5.7.3.1")], false)); // serverAuth

        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));
        return certificate.Export(X509ContentType.Pkcs12);
    }

    /// <summary>Carrega o PKCS#12 de forma utilizável pelo SslStream no Windows (chave não efêmera).</summary>
    public static X509Certificate2 Load(byte[] pkcs12) =>
        X509CertificateLoader.LoadPkcs12(pkcs12, null, X509KeyStorageFlags.UserKeySet);
}

/// <summary>Identidade simples em memória (testes e composição).</summary>
public sealed class ServerIdentity : IServerIdentity
{
    public ServerIdentity(Guid serverId, X509Certificate2 certificate)
    {
        ServerId = serverId;
        Certificate = certificate;
        Fingerprint = SHA256.HashData(certificate.RawData);
    }

    public Guid ServerId { get; }
    public X509Certificate2 Certificate { get; }
    public byte[] Fingerprint { get; }

    public static ServerIdentity CreateEphemeral()
    {
        var id = Guid.NewGuid();
        return new ServerIdentity(id, CertificateFactory.Load(CertificateFactory.CreatePkcs12(id)));
    }
}
