using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using ComandoPC.App.Ui;
using ComandoPC.Platform.Windows.Shell;
using ComandoPC.Server;

namespace ComandoPC.App.Views;

/// <summary>Assistente de primeira execução em 3 passos (prints P01–P03).</summary>
public partial class WizardWindow : Window
{
    private readonly AppHost _host;
    private readonly WindowManager _windows;
    private readonly UIElement[] _pages;
    private int _index;

    public WizardWindow(AppHost host, WindowManager windows)
    {
        InitializeComponent();
        _host = host;
        _windows = windows;
        _pages = [Page1, Page2, Page3];

        var logo = AppIcon.CreateImageSource(80);
        Logo1.Source = logo;
        Logo3.Source = logo;
        ComputerText.Text = $"Este computador: {host.Settings.EffectiveName}";
        var addresses = AppHost.LocalAddresses();
        AddressText.Text = addresses.Count > 0
            ? $"Endereço para adição manual: {addresses[0]} : {host.Settings.Port}"
            : "Nenhuma rede local ativa encontrada.";
        AutoStartBox.IsChecked = true;
        Render();
    }

    private void Render()
    {
        for (var i = 0; i < _pages.Length; i++)
            _pages[i].Visibility = i == _index ? Visibility.Visible : Visibility.Collapsed;

        BackButton.Visibility = _index == 0 ? Visibility.Hidden : Visibility.Visible;
        NextButton.Content = _index == _pages.Length - 1 ? "Concluído" : "Próximo";

        Dots.Children.Clear();
        for (var i = 0; i < _pages.Length; i++)
        {
            Dots.Children.Add(new Ellipse
            {
                Width = 8, Height = 8, Margin = new Thickness(4, 0, 4, 0),
                Fill = (Brush)FindResource(i <= _index ? "AccentBrush" : "BorderBrush"),
            });
        }
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (_index > 0) _index--;
        Render();
    }

    private async void OnNext(object sender, RoutedEventArgs e)
    {
        if (_index < _pages.Length - 1)
        {
            _index++;
            Render();
            return;
        }

        try
        {
            AutoStart.SetEnabled(AutoStartBox.IsChecked == true);
            await _host.ApplySettingsAsync(_host.Settings with { FirstRunCompleted = true });
        }
        catch (Exception ex)
        {
            _host.Log.Error("wizard.finish_failed", ex);
        }
        Close();
        if (_host.Devices.GetAll().Count == 0) _windows.ShowPairing();
    }

    private void OnShowCode(object sender, RoutedEventArgs e) => _windows.ShowPairing();
}
