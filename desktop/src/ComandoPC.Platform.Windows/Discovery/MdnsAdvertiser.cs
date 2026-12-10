using System.Runtime.InteropServices;
using ComandoPC.Protocol;
using ComandoPC.Server;
using static ComandoPC.Platform.Windows.Discovery.DnsSdNative;

namespace ComandoPC.Platform.Windows.Discovery;

/// <summary>
/// Anuncia o PC na rede local como <c>&lt;nome&gt;._comandopc._tcp.local</c>, com TXT id/v/fp,
/// para o iPhone encontrá-lo via Bonjour (NWBrowser).
/// </summary>
public sealed class MdnsAdvertiser : IDisposable
{
    private readonly IEventLog _log;
    private readonly RegisterComplete _callback; // mantido vivo enquanto o registro existir
    private IntPtr _request;
    private IntPtr _instance;

    public MdnsAdvertiser(IEventLog log)
    {
        _log = log;
        _callback = OnRegisterComplete;
    }

    public bool IsRegistered => _request != IntPtr.Zero;
    public uint LastStatus { get; private set; }
    public string? InstanceName { get; private set; }

    public event Action? StatusChanged;

    public void Register(string displayName, int port, Guid serverId, byte[] fingerprint)
    {
        Unregister();

        var hostName = global::System.Net.Dns.GetHostName() + ".local";
        InstanceName = $"{Sanitize(displayName)}.{ProtocolConstants.ServiceType}.local";
        string[] keys = ["id", "v", "fp"];
        string[] values = [serverId.ToString(), ProtocolConstants.Version.ToString(), Convert.ToHexString(fingerprint)[..16]];

        _instance = DnsServiceConstructInstance(InstanceName, hostName, IntPtr.Zero, IntPtr.Zero, (ushort)port, 0, 0,
            (uint)keys.Length, keys, values);
        if (_instance == IntPtr.Zero)
        {
            _log.Warn("mdns.construct_failed", ("instance", InstanceName));
            return;
        }

        var request = new RegisterRequest
        {
            Version = QueryRequestVersion1,
            InterfaceIndex = 0, // todas as interfaces
            ServiceInstance = _instance,
            RegisterCompletionCallback = Marshal.GetFunctionPointerForDelegate(_callback),
        };
        _request = Marshal.AllocHGlobal(Marshal.SizeOf<RegisterRequest>());
        Marshal.StructureToPtr(request, _request, false);

        var status = DnsServiceRegister(_request, IntPtr.Zero);
        if (status != DnsRequestPending)
        {
            _log.Warn("mdns.register_failed", ("status", status));
            LastStatus = status;
            FreeRequest();
            StatusChanged?.Invoke();
            return;
        }
        _log.Info("mdns.register_requested", ("instance", InstanceName), ("host", hostName), ("port", port));
    }

    public void Unregister()
    {
        if (_request == IntPtr.Zero) return;
        var status = DnsServiceDeRegister(_request, IntPtr.Zero);
        if (status != DnsRequestPending) _log.Warn("mdns.deregister_failed", ("status", status));
        // Pequena espera para o anúncio de saída ("goodbye") ser enviado antes de liberar a memória.
        Thread.Sleep(100);
        FreeRequest();
        _log.Info("mdns.unregistered");
    }

    private void OnRegisterComplete(uint status, IntPtr context, IntPtr instance)
    {
        LastStatus = status;
        if (instance != IntPtr.Zero) DnsServiceFreeInstance(instance);
        if (status == 0) _log.Info("mdns.registered", ("instance", InstanceName));
        else _log.Warn("mdns.register_status", ("status", status));
        StatusChanged?.Invoke();
    }

    private void FreeRequest()
    {
        if (_request != IntPtr.Zero) { Marshal.FreeHGlobal(_request); _request = IntPtr.Zero; }
        if (_instance != IntPtr.Zero) { DnsServiceFreeInstance(_instance); _instance = IntPtr.Zero; }
    }

    private static string Sanitize(string name)
    {
        var cleaned = new string(name.Where(c => !char.IsControl(c)).ToArray()).Replace('.', '-').Trim();
        return cleaned.Length == 0 ? "PC" : cleaned[..Math.Min(cleaned.Length, 40)];
    }

    public void Dispose() => Unregister();
}
