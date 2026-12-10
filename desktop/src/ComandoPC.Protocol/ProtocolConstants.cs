namespace ComandoPC.Protocol;

/// <summary>Valores fixos do protocolo v1. Devem ser idênticos no app iOS.</summary>
public static class ProtocolConstants
{
    public const int Version = 1;
    public const int DefaultPort = 47800;

    /// <summary>Tamanho máximo de um quadro (inclui ícones da barra de tarefas).</summary>
    public const int MaxFrameBytes = 256 * 1024;

    /// <summary>Tipo de serviço anunciado via Bonjour/mDNS.</summary>
    public const string ServiceType = "_comandopc._tcp";

    public const int NonceBytes = 32;
    public const int DeviceSecretBytes = 32;
    public const int ProofBytes = 32;
    public const int QrSecretBytes = 16;
    public const int PairingCodeDigits = 6;

    /// <summary>Nome usado como SNI na conexão TLS (o certificado é validado por impressão digital, não por nome).</summary>
    public const string TlsTargetHost = "comandopc";
}
