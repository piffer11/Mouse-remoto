using Microsoft.Win32;

namespace ComandoPC.Platform.Windows.Shell;

/// <summary>Início automático com o Windows via HKCU\...\Run (por usuário, sem administrador).</summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ComandoPC";
    public const string BackgroundArgument = "--background";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string value && value.Contains(CurrentExecutable(), StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
            key.SetValue(ValueName, $"\"{CurrentExecutable()}\" {BackgroundArgument}");
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private static string CurrentExecutable() =>
        Environment.ProcessPath ?? throw new InvalidOperationException("Caminho do executável indisponível.");
}
