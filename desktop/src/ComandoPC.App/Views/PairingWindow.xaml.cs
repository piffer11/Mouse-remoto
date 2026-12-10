using System.Windows;
using System.Windows.Threading;
using ComandoPC.Server;

namespace ComandoPC.App.Views;

/// <summary>Exibe o código de 6 dígitos (equivalente ao print P04), com validade, tentativas e renovação automática.</summary>
public partial class PairingWindow : Window
{
    private readonly AppHost _host;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly HashSet<Guid> _devicesAtOpen;
    private PairingCodeInfo? _shown;
    private bool _paired;

    public PairingWindow(AppHost host)
    {
        InitializeComponent();
        _host = host;
        _devicesAtOpen = host.Devices.GetAll().Select(d => d.DeviceId).ToHashSet();
        InstructionText.Text = $"No app, toque em \"{host.Settings.EffectiveName}\" e informe o código.";

        _host.Pairing.Changed += OnModelChanged;
        _host.Devices.Changed += OnModelChanged;
        _timer.Tick += (_, _) => Render();
        Loaded += (_, _) =>
        {
            _shown = _host.Pairing.EnsureActiveCode();
            Render();
            _timer.Start();
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _host.Pairing.Changed -= OnModelChanged;
            _host.Devices.Changed -= OnModelChanged;
            // Fechar a janela encerra a janela de pareamento: o código deixa de valer.
            _host.Pairing.Invalidate();
        };
    }

    private void OnModelChanged() => Dispatcher.BeginInvoke(Render);

    private void Render()
    {
        var newDevice = _host.Devices.GetAll().FirstOrDefault(d => !_devicesAtOpen.Contains(d.DeviceId));
        if (newDevice is not null)
        {
            ShowPaired(newDevice.Name);
            return;
        }
        if (_paired) return;

        var current = _host.Pairing.Current;
        var cooldown = _host.Pairing.CooldownRemaining;

        if (current is null && cooldown > TimeSpan.Zero)
        {
            CodeText.Text = "– – – – – –";
            ExpiryText.Text = "";
            ShowStatus($"Muitas tentativas incorretas. Aguarde {Math.Ceiling(cooldown.TotalSeconds)} s para gerar um novo código.", isError: true);
            NewCodeButton.IsEnabled = false;
            return;
        }

        if (current is null)
        {
            if (_shown is not null && DateTimeOffset.UtcNow < _shown.ExpiresAt)
            {
                // Código consumido por um pareamento correto: aguardando a confirmação neste PC.
                ShowStatus("Código aceito. Confirme o novo dispositivo na janela de aprovação.", isError: false);
                return;
            }
            current = _host.Pairing.GenerateNewCode(); // expirou: renova automaticamente
            if (current is null) return;
        }

        if (_shown is not null && current.Code == _shown.Code && current.AttemptsLeft < _shown.AttemptsLeft)
            ShowStatus($"Código incorreto digitado no celular. Restam {current.AttemptsLeft} tentativas.", isError: true);
        else if (_shown?.Code != current.Code)
            StatusText.Visibility = Visibility.Collapsed;

        _shown = current;
        NewCodeButton.IsEnabled = true;
        CodeText.Text = string.Join(" ", current.Code.ToCharArray());
        var remaining = current.ExpiresAt - DateTimeOffset.UtcNow;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        ExpiryText.Text = $"Válido por {remaining:m\\:ss} · {current.AttemptsLeft} tentativas restantes";
    }

    private void ShowPaired(string deviceName)
    {
        _paired = true;
        _timer.Stop();
        CodeText.Text = "✓";
        CodeText.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
        ExpiryText.Text = "";
        ShowStatus($"{deviceName} foi pareado com sucesso.", isError: false);
        NewCodeButton.Visibility = Visibility.Collapsed;
        DoneButton.Content = "Fechar";
    }

    private void ShowStatus(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerBrush" : "SuccessBrush");
        StatusText.Visibility = Visibility.Visible;
    }

    private void OnNewCode(object sender, RoutedEventArgs e)
    {
        _shown = _host.Pairing.GenerateNewCode();
        StatusText.Visibility = Visibility.Collapsed;
        Render();
    }

    private void OnDone(object sender, RoutedEventArgs e) => Close();
}
