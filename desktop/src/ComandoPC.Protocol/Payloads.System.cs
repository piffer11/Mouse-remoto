namespace ComandoPC.Protocol;

// Cargas úteis de comandos do sistema.

public static class PowerActions
{
    public const string Shutdown = "shutdown";
    public const string Restart = "restart";
    public const string Logoff = "logoff";
    public const string Sleep = "sleep";
    public const string Lock = "lock";
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Shutdown, Restart, Logoff, Sleep, Lock };
}

/// <summary>Comando de energia. A confirmação é feita no iPhone antes do envio.</summary>
public sealed record PowerPayload(string Action) : IValidatablePayload
{
    public string? Validate() => PowerActions.All.Contains(Action) ? null : "ação de energia inválida";
}
