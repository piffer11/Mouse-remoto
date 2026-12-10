namespace ComandoPC.Protocol;

// Cargas úteis dos comandos de mouse e teclado.

public sealed record MouseMovePayload(double Dx, double Dy) : IValidatablePayload
{
    public const double MaxDelta = 2000;

    public string? Validate() =>
        !double.IsFinite(Dx) || !double.IsFinite(Dy) ? "valor não finito"
        : Math.Abs(Dx) > MaxDelta || Math.Abs(Dy) > MaxDelta ? "deslocamento fora do limite"
        : null;
}

public static class MouseButtons
{
    public const string Left = "left";
    public const string Right = "right";
    public const string Middle = "middle";
    public static readonly IReadOnlySet<string> All = new HashSet<string> { Left, Right, Middle };
}

public static class ButtonActions
{
    public const string Click = "click";
    public const string DoubleClick = "double";
    public const string Down = "down";
    public const string Up = "up";
    public static readonly IReadOnlySet<string> All = new HashSet<string> { Click, DoubleClick, Down, Up };
}

public sealed record MouseButtonPayload(string Button, string Action) : IValidatablePayload
{
    public string? Validate() =>
        !MouseButtons.All.Contains(Button) ? "botão inválido"
        : !ButtonActions.All.Contains(Action) ? "ação inválida"
        : null;
}

/// <summary>Rolagem em "entalhes" de roda (1.0 = um entalhe). Frações são acumuladas no PC.</summary>
public sealed record MouseScrollPayload(double Dx, double Dy) : IValidatablePayload
{
    public const double MaxNotches = 100;

    public string? Validate() =>
        !double.IsFinite(Dx) || !double.IsFinite(Dy) ? "valor não finito"
        : Math.Abs(Dx) > MaxNotches || Math.Abs(Dy) > MaxNotches ? "rolagem fora do limite"
        : null;
}

public sealed record KeyTextPayload(string Text) : IValidatablePayload
{
    public const int MaxLength = 512;

    /// <summary>Aceita texto Unicode; dos caracteres de controle, apenas \n e \t.</summary>
    public string? Validate() =>
        string.IsNullOrEmpty(Text) || Text.Length > MaxLength ? "tamanho inválido"
        : Text.Any(c => char.IsControl(c) && c is not ('\n' or '\t')) ? "caractere de controle não permitido"
        : null;
}

public sealed record KeyPressPayload(string Key, string[]? Mods) : IValidatablePayload
{
    public string? Validate()
    {
        if (!KeyNames.IsKnown(Key)) return "tecla desconhecida";
        if (Mods is null) return null;
        if (Mods.Length > 4) return "modificadoras demais";
        if (Mods.Distinct(StringComparer.Ordinal).Count() != Mods.Length) return "modificadora repetida";
        return Mods.All(KeyNames.IsModifier) ? null : "modificadora inválida";
    }
}

/// <summary>
/// Um caractere enviado como tecla física do layout do PC, com modificadoras opcionais.
/// Útil para atalhos de players (YouTube "&gt;", VLC "]") que não reagem a texto Unicode.
/// </summary>
public sealed record KeyCharPayload(string Text, string[]? Mods) : IValidatablePayload
{
    public string? Validate()
    {
        if (Text is not { Length: 1 } || char.IsControl(Text[0]) || char.IsSurrogate(Text[0])) return "caractere inválido";
        if (Mods is null) return null;
        if (Mods.Length > 4) return "modificadoras demais";
        if (Mods.Distinct(StringComparer.Ordinal).Count() != Mods.Length) return "modificadora repetida";
        return Mods.All(KeyNames.IsModifier) ? null : "modificadora inválida";
    }
}

/// <summary>Pressionar ou soltar uma tecla isoladamente (modificadoras presas, por exemplo).</summary>
public sealed record KeyStatePayload(string Key) : IValidatablePayload
{
    public string? Validate() => KeyNames.IsKnown(Key) ? null : "tecla desconhecida";
}
