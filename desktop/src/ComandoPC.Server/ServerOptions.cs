using ComandoPC.Protocol;

namespace ComandoPC.Server;

/// <summary>Configuração centralizada do servidor. Os padrões seguem docs/03-protocolo.md.</summary>
public sealed record ServerOptions
{
    public int Port { get; init; } = ProtocolConstants.DefaultPort;

    /// <summary>Endereço de escuta. Null = todas as interfaces (IPv4 e IPv6). Loopback é usado em autotestes.</summary>
    public System.Net.IPAddress? ListenAddress { get; init; }
    public string ServerName { get; init; } = Environment.MachineName;

    /// <summary>Versão do software desktop e do sistema, enviadas no hello (exibidas no diagnóstico do iPhone).</summary>
    public string? AppVersion { get; init; }
    public string? OsDescription { get; init; }

    /// <summary>Tempo máximo entre conectar e se autenticar (ou pedir pareamento).</summary>
    public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Tempo que o PC espera o usuário digitar o código depois de pair.begin.</summary>
    public TimeSpan PairingInputTimeout { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>Tempo para o usuário aprovar o novo dispositivo no PC.</summary>
    public TimeSpan ApprovalTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Sem nenhuma mensagem por esse tempo, a sessão é encerrada (o app envia ping a cada 2 s).</summary>
    public TimeSpan SessionIdleTimeout { get; init; } = TimeSpan.FromSeconds(6);

    /// <summary>Teclas/botões presos são soltos se não houver comando nesse intervalo.</summary>
    public TimeSpan HeldInputTimeout { get; init; } = TimeSpan.FromSeconds(30);

    public TimeSpan PairingCodeLifetime { get; init; } = TimeSpan.FromSeconds(120);
    public int MaxPairingAttempts { get; init; } = 5;
    public TimeSpan PairingCooldown { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Intervalo mínimo entre pedidos pair.begin vindos do mesmo endereço (evita abrir janelas repetidamente).</summary>
    public TimeSpan PairBeginInterval { get; init; } = TimeSpan.FromSeconds(5);

    public int MaxAuthFailuresPerWindow { get; init; } = 10;
    public TimeSpan AuthFailureWindow { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Aceita somente endereços de rede local (privados, link-local, loopback).</summary>
    public bool LocalNetworkOnly { get; init; } = true;
}
