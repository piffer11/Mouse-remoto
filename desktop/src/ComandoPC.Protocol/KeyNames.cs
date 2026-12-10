namespace ComandoPC.Protocol;

/// <summary>
/// Nomes de teclas aceitos pelo protocolo (lista fechada, independente de plataforma).
/// O mapeamento para códigos do Windows fica em ComandoPC.Platform.Windows.
/// </summary>
public static class KeyNames
{
    public const string Shift = "shift";
    public const string Ctrl = "ctrl";
    public const string Alt = "alt";
    public const string Win = "win";
    public const string AltGr = "altgr";

    public static readonly IReadOnlySet<string> Modifiers = new HashSet<string>(StringComparer.Ordinal)
    {
        Shift, Ctrl, Alt, Win, AltGr,
    };

    private static readonly string[] Named =
    [
        "enter", "backspace", "delete", "tab", "escape", "space", "capslock",
        "insert", "home", "end", "pageup", "pagedown",
        "up", "down", "left", "right",
        "printscreen", "pause", "numlock", "scrolllock", "contextmenu",
        "num0", "num1", "num2", "num3", "num4", "num5", "num6", "num7", "num8", "num9",
        "numadd", "numsubtract", "nummultiply", "numdivide", "numdecimal", "numenter",
        "plus", "minus", "comma", "period",
        // Teclas globais de mídia, volume e navegador (funcionam com qualquer app em primeiro plano)
        "mediaplaypause", "medianext", "mediaprevious", "mediastop",
        "volumeup", "volumedown", "volumemute",
        "browserback", "browserforward", "browserrefresh", "browserstop", "browserhome", "browsersearch",
    ];

    private static readonly HashSet<string> All = BuildAll();

    private static HashSet<string> BuildAll()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        set.UnionWith(Modifiers);
        set.UnionWith(Named);
        for (var c = 'a'; c <= 'z'; c++) set.Add(c.ToString());
        for (var d = 0; d <= 9; d++) set.Add(d.ToString());
        for (var f = 1; f <= 24; f++) set.Add($"f{f}");
        return set;
    }

    public static IReadOnlyCollection<string> Known => All;

    public static bool IsKnown(string? key) => key is not null && All.Contains(key);

    public static bool IsModifier(string? key) => key is not null && Modifiers.Contains(key);
}
