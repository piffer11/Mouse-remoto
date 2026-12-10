using ComandoPC.Platform.Windows.Shell;
using ComandoPC.Server;
using Forms = System.Windows.Forms;

namespace ComandoPC.App.Ui;

/// <summary>Ícone e menu na bandeja do sistema: ponto de acesso principal do software desktop.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly AppHost _host;
    private readonly WindowManager _windows;
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _status;
    private readonly Forms.ToolStripMenuItem _toggleService;
    private readonly Forms.ToolStripMenuItem _autoStart;
    private readonly Dictionary<AppIcon.Variant, System.Drawing.Icon> _icons = new();

    public TrayIcon(AppHost host, WindowManager windows, Action exit)
    {
        _host = host;
        _windows = windows;

        _status = new Forms.ToolStripMenuItem { Enabled = false };
        _toggleService = new Forms.ToolStripMenuItem("Parar serviço", null, async (_, _) => await ToggleServiceAsync());
        _autoStart = new Forms.ToolStripMenuItem("Iniciar com o Windows", null, (_, _) => ToggleAutoStart());

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(_status);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Parear novo dispositivo…", null, (_, _) => _windows.ShowPairing()));
        menu.Items.Add(new Forms.ToolStripMenuItem("Dispositivos autorizados…", null, (_, _) => _windows.ShowDevices()));
        menu.Items.Add(new Forms.ToolStripMenuItem("Configurações e diagnóstico…", null, (_, _) => _windows.ShowSettings()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_toggleService);
        menu.Items.Add(new Forms.ToolStripMenuItem("Reiniciar serviço", null, async (_, _) => await _host.RestartServiceAsync()));
        menu.Items.Add(_autoStart);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Sair", null, (_, _) => exit()));
        menu.Opening += (_, _) => Refresh();

        _icon = new Forms.NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) _windows.ShowSettings(); };

        _host.StatusChanged += () => _windows.Dispatch(Refresh);
        _host.DeviceConnected += name => _windows.Dispatch(() =>
            _icon.ShowBalloonTip(3000, "ComandoPC", $"{name} conectado.", Forms.ToolTipIcon.Info));
        Refresh();
    }

    private void Refresh()
    {
        var variant = _host.State switch
        {
            ServerState.Running when _host.Server!.Sessions.Count > 0 => AppIcon.Variant.Connected,
            ServerState.Running => AppIcon.Variant.Normal,
            _ => AppIcon.Variant.Stopped,
        };
        if (!_icons.TryGetValue(variant, out var icon)) _icons[variant] = icon = AppIcon.Create(variant);
        _icon.Icon = icon;

        var status = _host.StatusText;
        _status.Text = status;
        // O texto do ícone da bandeja é limitado a 127 caracteres.
        var tooltip = $"ComandoPC — {status}";
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        _toggleService.Text = _host.State == ServerState.Running ? "Parar serviço" : "Iniciar serviço";
        _autoStart.Checked = AutoStart.IsEnabled();
    }

    private async Task ToggleServiceAsync()
    {
        if (_host.State == ServerState.Running) await _host.StopServiceAsync();
        else _host.StartService();
    }

    private void ToggleAutoStart()
    {
        AutoStart.SetEnabled(!AutoStart.IsEnabled());
        Refresh();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        foreach (var icon in _icons.Values) icon.Dispose();
    }
}
