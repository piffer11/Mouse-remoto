namespace ComandoPC.Platform.Windows.Storage;

/// <summary>Locais de dados do aplicativo, todos em %LOCALAPPDATA%\ComandoPC (por usuário e por máquina).</summary>
public sealed class AppPaths(string root)
{
    public static AppPaths Default { get; } =
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ComandoPC"));

    public string Root { get; } = root;
    public string Settings => Path.Combine(Root, "settings.json");
    public string Identity => Path.Combine(Root, "identity.dat");
    public string Devices => Path.Combine(Root, "devices.dat");
    public string Logs => Path.Combine(Root, "logs");
}
