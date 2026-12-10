using System.Text.Json;

namespace ComandoPC.Server;

public enum LogLevel { Debug, Info, Warning, Error }

/// <summary>Log estruturado. Nunca registre texto digitado, segredos ou códigos de pareamento.</summary>
public interface IEventLog
{
    void Write(LogLevel level, string eventName, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null);
}

public static class EventLogExtensions
{
    public static void Info(this IEventLog log, string eventName, params (string Key, object? Value)[] data) =>
        log.Write(LogLevel.Info, eventName, ToDictionary(data));

    public static void Warn(this IEventLog log, string eventName, params (string Key, object? Value)[] data) =>
        log.Write(LogLevel.Warning, eventName, ToDictionary(data));

    public static void Error(this IEventLog log, string eventName, Exception error, params (string Key, object? Value)[] data) =>
        log.Write(LogLevel.Error, eventName, ToDictionary(data), error);

    private static Dictionary<string, object?>? ToDictionary((string Key, object? Value)[] data) =>
        data.Length == 0 ? null : data.ToDictionary(d => d.Key, d => d.Value);
}

public sealed class NullEventLog : IEventLog
{
    public static readonly NullEventLog Instance = new();
    public void Write(LogLevel level, string eventName, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null) { }
}

/// <summary>Grava um objeto JSON por linha, com rotação diária e retenção de 7 arquivos.</summary>
public sealed class JsonLinesEventLog : IEventLog, IDisposable
{
    private readonly string _directory;
    private readonly LogLevel _minimum;
    private readonly Lock _gate = new();
    private StreamWriter? _writer;
    private DateOnly _currentDay;

    public JsonLinesEventLog(string directory, LogLevel minimum = LogLevel.Info)
    {
        _directory = directory;
        _minimum = minimum;
        Directory.CreateDirectory(directory);
        PruneOldFiles();
    }

    public string LogDirectory => _directory;

    public void Write(LogLevel level, string eventName, IReadOnlyDictionary<string, object?>? data = null, Exception? error = null)
    {
        if (level < _minimum) return;
        var entry = new Dictionary<string, object?>
        {
            ["ts"] = DateTimeOffset.Now.ToString("O"),
            ["level"] = level.ToString().ToLowerInvariant(),
            ["event"] = eventName,
        };
        if (data is not null) entry["data"] = data;
        if (error is not null) entry["error"] = new { type = error.GetType().Name, message = error.Message };

        string line;
        try { line = JsonSerializer.Serialize(entry); }
        catch (Exception ex) { line = JsonSerializer.Serialize(new { ts = entry["ts"], level = "error", @event = "log.serialize_failed", ex.Message }); }

        lock (_gate)
        {
            try
            {
                EnsureWriter();
                _writer!.WriteLine(line);
                _writer.Flush();
            }
            catch (IOException) { /* o log nunca deve derrubar o serviço */ }
        }
    }

    private void EnsureWriter()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (_writer is not null && today == _currentDay) return;
        _writer?.Dispose();
        _currentDay = today;
        var path = Path.Combine(_directory, $"comandopc-{today:yyyyMMdd}.jsonl");
        _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite));
    }

    private void PruneOldFiles()
    {
        try
        {
            foreach (var old in new DirectoryInfo(_directory).GetFiles("comandopc-*.jsonl")
                         .OrderByDescending(f => f.Name).Skip(7))
                old.Delete();
        }
        catch (IOException) { }
    }

    public void Dispose()
    {
        lock (_gate) { _writer?.Dispose(); _writer = null; }
    }
}
