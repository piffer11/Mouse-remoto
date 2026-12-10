using System.Windows;
using System.Windows.Threading;
using ComandoPC.App.Views;

namespace ComandoPC.App.Ui;

/// <summary>Abre cada janela uma única vez e a traz para frente se já estiver aberta.</summary>
public sealed class WindowManager(AppHost host, Dispatcher dispatcher)
{
    private readonly Dictionary<Type, Window> _open = new();

    public void Dispatch(Action action)
    {
        if (dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }

    public void ShowPairing() => Dispatch(() => Show(() => new PairingWindow(host)));
    public void ShowDevices() => Dispatch(() => Show(() => new DevicesWindow(host, this)));
    public void ShowSettings() => Dispatch(() => Show(() => new SettingsWindow(host, this)));
    public void ShowWizard() => Dispatch(() => Show(() => new WizardWindow(host, this)));

    private void Show<T>(Func<T> factory) where T : Window
    {
        if (_open.TryGetValue(typeof(T), out var existing))
        {
            if (existing.WindowState == WindowState.Minimized) existing.WindowState = WindowState.Normal;
            existing.Activate();
            return;
        }

        var window = factory();
        window.Icon = AppIcon.CreateImageSource();
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen; // não pode ser definido por Style
        window.Closed += (_, _) => _open.Remove(typeof(T));
        _open[typeof(T)] = window;
        window.Show();
        window.Activate();
    }

    public void CloseAll()
    {
        foreach (var window in _open.Values.ToList()) window.Close();
    }
}
