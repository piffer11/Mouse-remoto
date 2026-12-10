using ComandoPC.Protocol;

namespace ComandoPC.Platform.Windows.Input;

/// <summary>Código de tecla virtual do Windows e se ela pertence ao bloco "estendido".</summary>
public readonly record struct VirtualKey(ushort Code, bool Extended);

/// <summary>Converte os nomes de teclas do protocolo (<see cref="KeyNames"/>) em teclas virtuais do Windows.</summary>
public static class VirtualKeyMap
{
    private static readonly Dictionary<string, VirtualKey> Map = Build();

    public static bool TryGet(string name, out VirtualKey key) => Map.TryGetValue(name, out key);

    public static VirtualKey Get(string name) =>
        Map.TryGetValue(name, out var key) ? key : throw new ProtocolException(ErrorCodes.InvalidPayload, $"tecla sem mapeamento: {name}");

    public static IReadOnlyCollection<string> MappedNames => Map.Keys;

    private static Dictionary<string, VirtualKey> Build()
    {
        var map = new Dictionary<string, VirtualKey>(StringComparer.Ordinal)
        {
            // Modificadoras (lado esquerdo; AltGr = Alt direito)
            [KeyNames.Shift] = new(0xA0, false),
            [KeyNames.Ctrl] = new(0xA2, false),
            [KeyNames.Alt] = new(0xA4, false),
            [KeyNames.Win] = new(0x5B, true),
            [KeyNames.AltGr] = new(0xA5, true),

            ["enter"] = new(0x0D, false),
            ["backspace"] = new(0x08, false),
            ["delete"] = new(0x2E, true),
            ["tab"] = new(0x09, false),
            ["escape"] = new(0x1B, false),
            ["space"] = new(0x20, false),
            ["capslock"] = new(0x14, false),
            ["insert"] = new(0x2D, true),
            ["home"] = new(0x24, true),
            ["end"] = new(0x23, true),
            ["pageup"] = new(0x21, true),
            ["pagedown"] = new(0x22, true),
            ["up"] = new(0x26, true),
            ["down"] = new(0x28, true),
            ["left"] = new(0x25, true),
            ["right"] = new(0x27, true),
            ["printscreen"] = new(0x2C, true),
            ["pause"] = new(0x13, false),
            ["numlock"] = new(0x90, true),
            ["scrolllock"] = new(0x91, false),
            ["contextmenu"] = new(0x5D, true),

            ["numadd"] = new(0x6B, false),
            ["numsubtract"] = new(0x6D, false),
            ["nummultiply"] = new(0x6A, false),
            ["numdivide"] = new(0x6F, true),
            ["numdecimal"] = new(0x6E, false),
            ["numenter"] = new(0x0D, true),

            ["plus"] = new(0xBB, false),
            ["minus"] = new(0xBD, false),
            ["comma"] = new(0xBC, false),
            ["period"] = new(0xBE, false),

            ["mediaplaypause"] = new(0xB3, true),
            ["medianext"] = new(0xB0, true),
            ["mediaprevious"] = new(0xB1, true),
            ["mediastop"] = new(0xB2, true),
            ["volumeup"] = new(0xAF, true),
            ["volumedown"] = new(0xAE, true),
            ["volumemute"] = new(0xAD, true),
            ["browserback"] = new(0xA6, true),
            ["browserforward"] = new(0xA7, true),
            ["browserrefresh"] = new(0xA8, true),
            ["browserstop"] = new(0xA9, true),
            ["browsersearch"] = new(0xAA, true),
            ["browserhome"] = new(0xAC, true),
        };

        for (var c = 'a'; c <= 'z'; c++) map[c.ToString()] = new((ushort)char.ToUpperInvariant(c), false);
        for (var d = 0; d <= 9; d++)
        {
            map[d.ToString()] = new((ushort)('0' + d), false);
            map[$"num{d}"] = new((ushort)(0x60 + d), false);
        }
        for (var f = 1; f <= 24; f++) map[$"f{f}"] = new((ushort)(0x70 + f - 1), false);
        return map;
    }
}
