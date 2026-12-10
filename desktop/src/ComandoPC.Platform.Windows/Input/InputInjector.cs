using System.ComponentModel;
using System.Runtime.InteropServices;
using ComandoPC.Protocol;
using static ComandoPC.Platform.Windows.Input.NativeInput;

namespace ComandoPC.Platform.Windows.Input;

/// <summary>
/// Injeta mouse e teclado no Windows via SendInput. Acumula frações de movimento e de rolagem
/// para que deslocamentos pequenos e suaves não se percam.
/// Limitação: o Windows bloqueia (sem avisar) entrada em janelas executadas como administrador (UIPI).
/// </summary>
public sealed class InputInjector
{
    private const int WheelDelta = 120;
    private static readonly int InputSize = Marshal.SizeOf<NativeInput.Input>();

    private readonly Lock _gate = new();
    private double _moveX, _moveY, _wheelX, _wheelY;

    public void MoveRelative(double dx, double dy)
    {
        int x, y;
        lock (_gate)
        {
            _moveX += dx;
            _moveY += dy;
            x = (int)Math.Truncate(_moveX);
            y = (int)Math.Truncate(_moveY);
            _moveX -= x;
            _moveY -= y;
        }
        if (x != 0 || y != 0) Send(Mouse(MouseeventfMove, x, y));
    }

    /// <summary>Rolagem em entalhes. dy &gt; 0 rola para baixo; dx &gt; 0 rola para a direita.</summary>
    public void Scroll(double dy, double dx)
    {
        int vertical, horizontal;
        lock (_gate)
        {
            _wheelY += -dy * WheelDelta;
            _wheelX += dx * WheelDelta;
            vertical = (int)Math.Truncate(_wheelY);
            horizontal = (int)Math.Truncate(_wheelX);
            _wheelY -= vertical;
            _wheelX -= horizontal;
        }
        if (vertical != 0) Send(Mouse(MouseeventfWheel, data: vertical));
        if (horizontal != 0) Send(Mouse(MouseeventfHWheel, data: horizontal));
    }

    public void Button(string button, bool down) => Send(Mouse(ButtonFlag(button, down)));

    public void Click(string button, int count)
    {
        var inputs = new NativeInput.Input[count * 2];
        for (var i = 0; i < count; i++)
        {
            inputs[i * 2] = Mouse(ButtonFlag(button, down: true));
            inputs[i * 2 + 1] = Mouse(ButtonFlag(button, down: false));
        }
        Send(inputs);
    }

    public void KeyDown(string key) => Send(KeyInput(key, up: false));

    public void KeyUp(string key) => Send(KeyInput(key, up: true));

    /// <summary>Pressiona as modificadoras, a tecla, e solta tudo na ordem inversa (ex.: Ctrl+C).</summary>
    public void Press(string key, IReadOnlyList<string> modifiers)
    {
        var inputs = new List<NativeInput.Input>(modifiers.Count * 2 + 2);
        inputs.AddRange(modifiers.Select(m => KeyInput(m, up: false)));
        inputs.Add(KeyInput(key, up: false));
        inputs.Add(KeyInput(key, up: true));
        inputs.AddRange(modifiers.Reverse().Select(m => KeyInput(m, up: true)));
        Send(inputs.ToArray());
    }

    /// <summary>
    /// Pressiona a tecla física que produz <paramref name="c"/> no layout de teclado da janela em primeiro plano,
    /// com as modificadoras que esse layout exige (Shift, AltGr) mais as extras pedidas.
    /// Retorna false se o caractere não existe nesse layout. Teclas mortas (~ ^ ´ ` no ABNT2) ficam pendentes
    /// até o próximo caractere, como num teclado físico.
    /// </summary>
    public bool PressChar(char c, IReadOnlyList<string> extraModifiers, Func<string, bool> isHeld)
    {
        var layout = GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));
        var scan = VkKeyScanEx(c, layout);
        if (scan == -1) return false;

        var vk = (ushort)(scan & 0xFF);
        var shiftState = (scan >> 8) & 0xFF;
        var modifiers = new List<string>();
        if ((shiftState & 1) != 0) modifiers.Add(KeyNames.Shift);
        if ((shiftState & 2) != 0) modifiers.Add(KeyNames.Ctrl);
        if ((shiftState & 4) != 0) modifiers.Add(KeyNames.Alt); // Ctrl+Alt = AltGr no Windows
        foreach (var extra in extraModifiers)
            if (!modifiers.Contains(extra)) modifiers.Add(extra);
        modifiers.RemoveAll(m => isHeld(m));

        var inputs = new List<NativeInput.Input>(modifiers.Count * 2 + 2);
        inputs.AddRange(modifiers.Select(m => KeyInput(m, up: false)));
        inputs.Add(Key(vk, up: false, extended: false));
        inputs.Add(Key(vk, up: true, extended: false));
        inputs.AddRange(Enumerable.Reverse(modifiers).Select(m => KeyInput(m, up: true)));
        Send(inputs.ToArray());
        return true;
    }

    /// <summary>
    /// Digita texto como caracteres Unicode: funciona com acentos (ç, ã, é...) em qualquer layout de teclado.
    /// \n vira Enter e \t vira Tab.
    /// </summary>
    public void TypeText(string text)
    {
        var inputs = new List<NativeInput.Input>(text.Length * 2);
        foreach (var c in text)
        {
            switch (c)
            {
                case '\n':
                    inputs.Add(KeyInput("enter", up: false));
                    inputs.Add(KeyInput("enter", up: true));
                    break;
                case '\t':
                    inputs.Add(KeyInput("tab", up: false));
                    inputs.Add(KeyInput("tab", up: true));
                    break;
                case '\r':
                    break;
                default:
                    inputs.Add(Unicode(c, up: false));
                    inputs.Add(Unicode(c, up: true));
                    break;
            }
        }
        if (inputs.Count > 0) Send(inputs.ToArray());
    }

    /// <summary>Posição atual do cursor (diagnóstico e testes).</summary>
    public static (int X, int Y) CursorPosition() =>
        GetCursorPos(out var p) ? (p.X, p.Y) : throw new Win32Exception(Marshal.GetLastWin32Error());

    private static NativeInput.Input KeyInput(string key, bool up)
    {
        var vk = VirtualKeyMap.Get(key);
        return Key(vk.Code, up, vk.Extended);
    }

    private static uint ButtonFlag(string button, bool down) => button switch
    {
        MouseButtons.Left => down ? MouseeventfLeftDown : MouseeventfLeftUp,
        MouseButtons.Right => down ? MouseeventfRightDown : MouseeventfRightUp,
        MouseButtons.Middle => down ? MouseeventfMiddleDown : MouseeventfMiddleUp,
        _ => throw new ProtocolException(ErrorCodes.InvalidPayload, $"botão {button}"),
    };

    private static void Send(params NativeInput.Input[] inputs)
    {
        var sent = SendInput((uint)inputs.Length, inputs, InputSize);
        if (sent != inputs.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"SendInput enviou {sent} de {inputs.Length} eventos");
    }
}
