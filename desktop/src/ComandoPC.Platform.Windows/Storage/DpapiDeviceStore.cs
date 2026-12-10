using System.Text.Json;
using ComandoPC.Server;

namespace ComandoPC.Platform.Windows.Storage;

/// <summary>Dispositivos autorizados, persistidos num arquivo JSON inteiramente cifrado com DPAPI.</summary>
public sealed class DpapiDeviceStore : IDeviceStore
{
    private readonly string _path;
    private readonly IEventLog _log;
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, DeviceRecord> _devices;

    public DpapiDeviceStore(string path, IEventLog log)
    {
        _path = path;
        _log = log;
        _devices = Load();
    }

    public event Action? Changed;

    public IReadOnlyList<DeviceRecord> GetAll()
    {
        lock (_gate) return _devices.Values.OrderBy(d => d.CreatedAt).ToList();
    }

    public DeviceRecord? Find(Guid deviceId)
    {
        lock (_gate) return _devices.GetValueOrDefault(deviceId);
    }

    public void Add(DeviceRecord device)
    {
        lock (_gate)
        {
            _devices[device.DeviceId] = device;
            Save();
        }
        Changed?.Invoke();
    }

    public bool Remove(Guid deviceId)
    {
        lock (_gate)
        {
            if (!_devices.Remove(deviceId)) return false;
            Save();
        }
        _log.Info("device.revoked", ("device", deviceId));
        Changed?.Invoke();
        return true;
    }

    public void MarkSeen(Guid deviceId, DateTimeOffset when)
    {
        lock (_gate)
        {
            if (!_devices.TryGetValue(deviceId, out var device)) return;
            _devices[deviceId] = device with { LastSeenAt = when };
            Save();
        }
        Changed?.Invoke();
    }

    private Dictionary<Guid, DeviceRecord> Load()
    {
        try
        {
            var bytes = ProtectedFile.Read(_path);
            if (bytes is null) return [];
            var list = JsonSerializer.Deserialize<List<DeviceDto>>(bytes) ?? [];
            return list.Select(d => d.ToRecord()).ToDictionary(d => d.DeviceId);
        }
        catch (Exception ex)
        {
            // Arquivo corrompido ou de outro usuário: preserva para análise e recomeça vazio (é preciso parear de novo).
            _log.Error("devices.load_failed", ex);
            TryQuarantine();
            return [];
        }
    }

    private void Save()
    {
        var dtos = _devices.Values.Select(DeviceDto.From).ToList();
        ProtectedFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(dtos));
    }

    private void TryQuarantine()
    {
        try { if (File.Exists(_path)) File.Move(_path, _path + $".corrupt-{DateTime.Now:yyyyMMddHHmmss}"); }
        catch (IOException) { }
    }

    private sealed record DeviceDto(Guid DeviceId, string Name, string Secret, DateTimeOffset CreatedAt, DateTimeOffset? LastSeenAt)
    {
        public static DeviceDto From(DeviceRecord r) => new(r.DeviceId, r.Name, Convert.ToBase64String(r.Secret), r.CreatedAt, r.LastSeenAt);
        public DeviceRecord ToRecord() => new(DeviceId, Name, Convert.FromBase64String(Secret), CreatedAt, LastSeenAt);
    }
}
