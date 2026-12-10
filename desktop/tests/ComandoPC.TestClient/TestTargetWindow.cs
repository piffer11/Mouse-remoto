using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace ComandoPC.TestClient;

/// <summary>
/// Janela-alvo do autoteste: recebe a digitação e os cliques injetados pelo servidor, para conferir
/// o resultado real no Windows. Os testes de entrada só rodam se esta janela estiver em primeiro plano,
/// para nunca digitar em outro programa do usuário.
/// </summary>
internal sealed class TestTargetWindow : IDisposable
{
    private readonly ManualResetEventSlim _ready = new();
    private Forms.Form _form = null!;
    private Forms.RichTextBox _text = null!;
    private Forms.Panel _clickPanel = null!;

    public ConcurrentQueue<string> MouseEvents { get; } = new();

    private TestTargetWindow()
    {
        var thread = new Thread(() =>
        {
            Forms.Application.SetHighDpiMode(Forms.HighDpiMode.PerMonitorV2); // coordenadas físicas, iguais às do SendInput
            Forms.Application.EnableVisualStyles();
            _form = new Forms.Form
            {
                Text = "ComandoPC — autoteste (não feche)",
                Width = 520, Height = 360, TopMost = true,
                StartPosition = Forms.FormStartPosition.CenterScreen,
            };
            _text = new Forms.RichTextBox { Dock = Forms.DockStyle.Top, Height = 150, AcceptsTab = true, Font = new System.Drawing.Font("Segoe UI", 11) };
            _clickPanel = new Forms.Panel { Dock = Forms.DockStyle.Fill, BackColor = System.Drawing.Color.FromArgb(0xEF, 0xF4, 0xFF) };
            _clickPanel.Controls.Add(new Forms.Label { Text = "Área de cliques", AutoSize = true, Left = 10, Top = 10 });
            _clickPanel.MouseDown += (_, e) => MouseEvents.Enqueue($"down:{e.Button}");
            _clickPanel.MouseUp += (_, e) => MouseEvents.Enqueue($"up:{e.Button}");
            _form.Controls.Add(_clickPanel);
            _form.Controls.Add(_text);
            _form.Shown += (_, _) => _ready.Set();
            Forms.Application.Run(_form);
        }) { IsBackground = true, Name = "TestTarget" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public static TestTargetWindow Open()
    {
        var window = new TestTargetWindow();
        if (!window._ready.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("janela de teste não abriu");
        return window;
    }

    public string Text => Invoke(() => _text.Text);

    /// <summary>Traz a janela para frente e foca a caixa de texto. Retorna se ela de fato ficou em primeiro plano.</summary>
    public bool FocusText()
    {
        var handle = Invoke(() => _form.Handle);
        BringToFront(handle);
        Invoke(() => { _text.Clear(); _text.Focus(); return 0; });
        Thread.Sleep(150);
        return GetForegroundWindow() == handle && Invoke(() => _text.Focused);
    }

    public bool IsForeground => GetForegroundWindow() == Invoke(() => _form.Handle);

    /// <summary>Centro da área de cliques, em coordenadas de tela.</summary>
    public (int X, int Y) ClickAreaCenter() => Invoke(() =>
    {
        var p = _clickPanel.PointToScreen(new System.Drawing.Point(_clickPanel.Width / 2, _clickPanel.Height / 2));
        return (p.X, p.Y);
    });

    /// <summary>Confere se o cursor está exatamente sobre a área de cliques (nunca clicar em outro lugar).</summary>
    public bool IsCursorOverClickArea()
    {
        var panel = Invoke(() => _clickPanel.Handle);
        return GetCursorPos(out var p) && WindowFromPoint(p) == panel;
    }

    private T Invoke<T>(Func<T> func) => (T)_form.Invoke(func);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { public int X; public int Y; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);

    private static void BringToFront(IntPtr handle)
    {
        // Contorna a trava de primeiro plano do Windows anexando-se temporariamente à thread da janela ativa.
        var foreground = GetForegroundWindow();
        var foregroundThread = GetWindowThreadProcessId(foreground, IntPtr.Zero);
        var currentThread = GetCurrentThreadId();
        var attached = foregroundThread != currentThread && AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            ShowWindow(handle, 9 /* SW_RESTORE */);
            SetForegroundWindow(handle);
            BringWindowToTop(handle);
        }
        finally
        {
            if (attached) AttachThreadInput(currentThread, foregroundThread, false);
        }
        Thread.Sleep(200);
    }

    public void Dispose()
    {
        try { _form.Invoke(() => _form.Close()); } catch (Exception) { }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr processId);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
}

internal static class NativeTestHelpers
{
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);

    public static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
}
