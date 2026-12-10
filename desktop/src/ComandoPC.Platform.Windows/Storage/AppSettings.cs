using System.Text.Json;
using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Platform.Windows.Storage;

/// <summary>Preferências não sensíveis do software desktop (JSON legível).</summary>
public sealed record AppSettings
{
    /// <summary>Porta TCP de escuta.</summary>
    public int Port { get; init; } = ProtocolConstants.DefaultPort;

    /// <summary>Nome exibido no iPhone. Vazio = nome do computador.</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>Exibe o assistente de configuração na próxima abertura.</summary>
    public bool FirstRunCompleted { get; init; }

    /// <summary>Permite que dispositivos pareados desliguem, reiniciem, suspendam, bloqueiem ou encerrem a sessão.</summary>
    public bool AllowPowerCommands { get; init; } = true;

    public string EffectiveName => string.IsNullOrWhiteSpace(DisplayName) ? Environment.MachineName : DisplayName.Trim();

    public string? Validate() =>
        Port is < 1024 or > 65535 ? "A porta deve estar entre 1024 e 65535."
        : DisplayName.Length > 40 || DisplayName.Any(char.IsControl) ? "Nome inválido (máximo de 40 caracteres)."
        : null;
}

public sealed class SettingsStore(string path, IEventLog log)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(path)) return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings();
            if (settings.Validate() is { } problem)
            {
                log.Warn("settings.invalid", ("problem", problem));
                return new AppSettings { FirstRunCompleted = settings.FirstRunCompleted };
            }
            return settings;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            log.Error("settings.load_failed", ex);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        if (settings.Validate() is { } problem) throw new ArgumentException(problem);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        File.Move(temp, path, overwrite: true);
    }
}
