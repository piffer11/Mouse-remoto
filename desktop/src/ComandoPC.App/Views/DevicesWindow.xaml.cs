using System.Globalization;
using System.Windows;
using ComandoPC.App.Ui;

namespace ComandoPC.App.Views;

/// <summary>Lista os dispositivos autorizados e permite revogar o acesso (seção 15 da especificação).</summary>
public partial class DevicesWindow : Window
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly AppHost _host;
    private readonly WindowManager _windows;

    public DevicesWindow(AppHost host, WindowManager windows)
    {
        InitializeComponent();
        _host = host;
        _windows = windows;
        _host.Devices.Changed += OnChanged;
        _host.StatusChanged += OnChanged;
        Closed += (_, _) =>
        {
            _host.Devices.Changed -= OnChanged;
            _host.StatusChanged -= OnChanged;
        };
        Render();
    }

    private void OnChanged() => Dispatcher.BeginInvoke(Render);

    private void Render()
    {
        var connected = _host.Server?.Sessions.Snapshot.Select(s => s.DeviceId).ToHashSet() ?? [];
        var rows = _host.Devices.GetAll().Select(d => new DeviceRow(
            d.DeviceId,
            d.Name,
            $"Pareado em {d.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr)}" +
            (d.LastSeenAt is { } seen ? $" · último uso {seen.ToLocalTime().ToString("dd/MM/yyyy HH:mm", PtBr)}" : ""),
            connected.Contains(d.DeviceId) ? Visibility.Visible : Visibility.Collapsed)).ToList();

        DeviceList.ItemsSource = rows;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnRevoke(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid deviceId }) return;
        var device = _host.Devices.Find(deviceId);
        if (device is null) return;

        var answer = MessageBox.Show(this,
            $"Revogar o acesso de \"{device.Name}\"?\n\nSe estiver conectado, a conexão será encerrada agora. Para usar de novo, será preciso parear com um novo código.",
            "Revogar dispositivo", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer == MessageBoxResult.Yes) _host.Devices.Remove(deviceId);
    }

    private void OnPairNew(object sender, RoutedEventArgs e) => _windows.ShowPairing();

    private sealed record DeviceRow(Guid DeviceId, string Name, string Detail, Visibility ConnectedVisibility);
}
