using System.Windows;
using ComandoPC.App.Ui;
using ComandoPC.App.Views;
using ComandoPC.Server;

namespace ComandoPC.App;

/// <summary>Ponto de entrada: instância única, composição e ícone na bandeja (sem janela principal).</summary>
public partial class App : Application
{
    private const string MutexName = @"Local\ComandoPC.App";
    private const string ShowEventName = @"Local\ComandoPC.App.Show";

    private Mutex? _singleInstance;
    private EventWaitHandle? _showSignal;
    private AppHost? _host;
    private TrayIcon? _tray;
    private WindowManager? _windows;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        if (!isFirst)
        {
            // Já está rodando: pede para a instância existente abrir as configurações e encerra.
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var signal))
            {
                signal.Set();
                signal.Dispose();
            }
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        try
        {
            var approver = new UiPairingApprover(Dispatcher);
            _host = AppHost.Create(approver);
            _windows = new WindowManager(_host, Dispatcher);
            _tray = new TrayIcon(_host, _windows, ExitApplication);

            _host.Pairing.PairingRequested += _ => _windows.ShowPairing();
            _host.StartService();
            ListenForShowRequests();

            var background = e.Args.Contains(Platform.Windows.Shell.AutoStart.BackgroundArgument);
            if (!_host.Settings.FirstRunCompleted) _windows.ShowWizard();
            else if (!background) _windows.ShowSettings();

            if (_host.State == ServerState.Faulted)
                MessageBox.Show($"O serviço não pôde ser iniciado.\n\n{_host.Server?.LastError}\n\nAltere a porta em Configurações.",
                    "ComandoPC", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            _host?.Log.Error("app.startup_failed", ex);
            MessageBox.Show($"Falha ao iniciar o ComandoPC:\n\n{ex.Message}", "ComandoPC", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void ListenForShowRequests()
    {
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var signal = _showSignal;
        var thread = new Thread(() =>
        {
            try
            {
                while (signal.WaitOne()) _windows?.ShowSettings();
            }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true, Name = "ShowRequests" };
        thread.Start();
    }

    private async void ExitApplication()
    {
        _windows?.CloseAll();
        _tray?.Dispose();
        _tray = null;
        if (_host is not null)
        {
            await _host.DisposeAsync();
            _host = null;
        }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _showSignal?.Dispose();
        if (_singleInstance is not null)
        {
            try { _singleInstance.ReleaseMutex(); } catch (ApplicationException) { }
            _singleInstance.Dispose();
        }
        base.OnExit(e);
    }
}
