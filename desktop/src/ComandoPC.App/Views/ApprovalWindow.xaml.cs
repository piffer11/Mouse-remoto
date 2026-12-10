using System.Net;
using System.Windows;
using System.Windows.Threading;
using ComandoPC.App.Ui;
using ComandoPC.Server;

namespace ComandoPC.App.Views;

/// <summary>Confirmação, no PC, de que o novo dispositivo pode ser autorizado.</summary>
public partial class ApprovalWindow : Window
{
    private readonly TaskCompletionSource<bool> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ApprovalWindow(string deviceName, IPAddress address)
    {
        InitializeComponent();
        Icon = AppIcon.CreateImageSource();
        DeviceNameText.Text = deviceName;
        AddressText.Text = $"Endereço na rede: {address}";
        Closed += (_, _) => _result.TrySetResult(false);
    }

    public static Task<bool> AskAsync(string deviceName, IPAddress address, CancellationToken ct)
    {
        var window = new ApprovalWindow(deviceName, address);
        // Tempo esgotado ou conexão encerrada: fecha a janela e recusa.
        var registration = ct.Register(() => window.Dispatcher.BeginInvoke(window.Close));
        window._result.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);
        window.Show();
        window.Activate();
        return window._result.Task;
    }

    private void OnAllow(object sender, RoutedEventArgs e)
    {
        _result.TrySetResult(true);
        Close();
    }

    private void OnDeny(object sender, RoutedEventArgs e) => Close();
}

/// <summary>Implementação de <see cref="IPairingApprover"/> que pergunta ao usuário na interface.</summary>
public sealed class UiPairingApprover(Dispatcher dispatcher) : IPairingApprover
{
    public Task<bool> ApproveAsync(string deviceName, IPAddress remoteAddress, CancellationToken ct) =>
        dispatcher.InvokeAsync(() => ApprovalWindow.AskAsync(deviceName, remoteAddress, ct)).Task.Unwrap();
}
