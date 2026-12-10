using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using ComandoPC.App.Ui;
using ComandoPC.Platform.Windows.Discovery;
using ComandoPC.Platform.Windows.Shell;
using ComandoPC.Server;

namespace ComandoPC.App.Views;

/// <summary>Configurações do software desktop (seção 14, "Software desktop") e informações de diagnóstico.</summary>
public partial class SettingsWindow : Window
{
    private readonly AppHost _host;
    private readonly WindowManager _windows;

    public SettingsWindow(AppHost host, WindowManager windows)
    {
        InitializeComponent();
        _host = host;
        _windows = windows;

        LogoImage.Source = AppIcon.CreateImageSource(80);
        VersionText.Text = $"Versão {AppHost.Version} · software desktop";
        NameBox.Text = host.Settings.DisplayName;
        NameHint.Text = $"Deixe em branco para usar o nome do computador ({Environment.MachineName}).";
        PortBox.Text = host.Settings.Port.ToString();
        AutoStartBox.IsChecked = AutoStart.IsEnabled();
        AllowPowerBox.IsChecked = host.Settings.AllowPowerCommands;
        FingerprintText.Text = host.FingerprintText;
        DataPathText.Text = $"Dados e logs: {host.Paths.Root}";

        _host.StatusChanged += OnChanged;
        _host.Devices.Changed += OnChanged;
        _host.Advertiser.StatusChanged += OnChanged;
        Closed += (_, _) =>
        {
            _host.StatusChanged -= OnChanged;
            _host.Devices.Changed -= OnChanged;
            _host.Advertiser.StatusChanged -= OnChanged;
        };
        Render();
    }

    private void OnChanged() => Dispatcher.BeginInvoke(Render);

    private void Render()
    {
        StatusText.Text = _host.StatusText;
        StatusDot.Fill = (Brush)FindResource(_host.State switch
        {
            ServerState.Running => "SuccessBrush",
            ServerState.Faulted => "DangerBrush",
            _ => "MutedBrush",
        });
        ToggleServiceButton.Content = _host.State == ServerState.Running ? "Parar" : "Iniciar";

        var port = _host.Server?.BoundPort is > 0 and var p ? p : _host.Settings.Port;
        var addresses = AppHost.LocalAddresses();
        AddressesText.Text = addresses.Count == 0
            ? "Nenhuma rede local ativa encontrada."
            : string.Join(Environment.NewLine, addresses.Select(a => $"{a} : {port}"));

        MdnsText.Text = _host.Advertiser.IsRegistered
            ? _host.Advertiser.LastStatus == 0
                ? $"Anunciado na rede como \"{_host.Settings.EffectiveName}\" (Bonjour/mDNS)."
                : $"Anúncio na rede com problema (código {_host.Advertiser.LastStatus}). A adição manual por IP continua funcionando."
            : "Anúncio na rede inativo (serviço parado).";

        DevicesButton.Content = $"Dispositivos ({_host.Devices.GetAll().Count})…";
    }

    private async void OnToggleService(object sender, RoutedEventArgs e)
    {
        if (_host.State == ServerState.Running) await _host.StopServiceAsync();
        else _host.StartService();
    }

    private async void OnRestartService(object sender, RoutedEventArgs e) => await _host.RestartServiceAsync();

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(PortBox.Text.Trim(), out var port))
        {
            ShowSaveMessage("A porta deve ser um número.", isError: true);
            return;
        }

        var updated = _host.Settings with
        {
            DisplayName = NameBox.Text.Trim(),
            Port = port,
            AllowPowerCommands = AllowPowerBox.IsChecked == true,
        };
        if (updated.Validate() is { } problem)
        {
            ShowSaveMessage(problem, isError: true);
            return;
        }

        try
        {
            AutoStart.SetEnabled(AutoStartBox.IsChecked == true);
            await _host.ApplySettingsAsync(updated);
            ShowSaveMessage(_host.State == ServerState.Faulted ? $"Salvo, mas o serviço falhou: {_host.Server?.LastError}" : "Configurações salvas.",
                isError: _host.State == ServerState.Faulted);
        }
        catch (Exception ex)
        {
            _host.Log.Error("settings.save_failed", ex);
            ShowSaveMessage($"Não foi possível salvar: {ex.Message}", isError: true);
        }
    }

    private void ShowSaveMessage(string text, bool isError)
    {
        SaveMessage.Text = text;
        SaveMessage.Foreground = (Brush)FindResource(isError ? "DangerBrush" : "SuccessBrush");
    }

    private async void OnTestDiscovery(object sender, RoutedEventArgs e)
    {
        DiscoverButton.IsEnabled = false;
        DiscoverResult.Text = "Procurando…";
        try
        {
            var found = await MdnsBrowser.BrowseAsync(TimeSpan.FromSeconds(3));
            var self = found.FirstOrDefault(s => s.Txt.GetValueOrDefault("id") == _host.Identity.ServerId.ToString());
            DiscoverResult.Text = self is not null
                ? $"OK: este PC está visível na rede (porta {self.Port})."
                : found.Count > 0
                    ? $"{found.Count} PC(s) encontrados, mas não este."
                    : "Nenhum PC encontrado. Verifique o serviço e a rede.";
        }
        catch (Exception ex)
        {
            DiscoverResult.Text = $"Falha no teste: {ex.Message}";
        }
        finally
        {
            DiscoverButton.IsEnabled = true;
        }
    }

    private void OnDevices(object sender, RoutedEventArgs e) => _windows.ShowDevices();
    private void OnPair(object sender, RoutedEventArgs e) => _windows.ShowPairing();
    private void OnWizard(object sender, RoutedEventArgs e) => _windows.ShowWizard();

    private void OnOpenLogs(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_host.Paths.Logs);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_host.Paths.Logs}\"") { UseShellExecute = true });
    }
}
