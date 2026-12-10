using System.Runtime.InteropServices;

namespace ComandoPC.Platform.Windows.Discovery;

/// <summary>API DNS-SD nativa do Windows 10 1809+ (dnsapi.dll). Dispensa bibliotecas externas ou o Bonjour da Apple.</summary>
internal static class DnsSdNative
{
    public const uint QueryRequestVersion1 = 1;
    public const uint DnsRequestPending = 9506;
    public const ushort DnsTypePtr = 12;
    public const int DnsFreeRecordList = 1;

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate void RegisterComplete(uint status, IntPtr queryContext, IntPtr instance);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate void BrowseCallback(uint status, IntPtr queryContext, IntPtr dnsRecord);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate void ResolveComplete(uint status, IntPtr queryContext, IntPtr instance);

    [StructLayout(LayoutKind.Sequential)]
    public struct RegisterRequest
    {
        public uint Version;
        public uint InterfaceIndex;
        public IntPtr ServiceInstance;
        public IntPtr RegisterCompletionCallback;
        public IntPtr QueryContext;
        public IntPtr Credentials;
        public int UnicastEnabled;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BrowseRequest
    {
        public uint Version;
        public uint InterfaceIndex;
        public IntPtr QueryName;
        public IntPtr BrowseCallback;
        public IntPtr QueryContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ResolveRequest
    {
        public uint Version;
        public uint InterfaceIndex;
        public IntPtr QueryName;
        public IntPtr ResolveCompletionCallback;
        public IntPtr QueryContext;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ServiceCancel
    {
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct ServiceInstance
    {
        public IntPtr InstanceName;
        public IntPtr HostName;
        public IntPtr Ip4Address;
        public IntPtr Ip6Address;
        public ushort Port;
        public ushort Priority;
        public ushort Weight;
        public uint PropertyCount;
        public IntPtr Keys;
        public IntPtr Values;
        public uint InterfaceIndex;
    }

    /// <summary>Cabeçalho do DNS_RECORDW (apenas os campos usados; Data começa no deslocamento 32 em x64).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct DnsRecordHeader
    {
        public IntPtr Next;
        public IntPtr Name;
        public ushort Type;
        public ushort DataLength;
        public uint Flags;
        public uint Ttl;
        public uint Reserved;
        public IntPtr DataPtrNameHost;
    }

    [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr DnsServiceConstructInstance(string serviceName, string hostName, IntPtr ip4, IntPtr ip6,
        ushort port, ushort priority, ushort weight, uint propertiesCount, string[] keys, string[] values);

    [DllImport("dnsapi.dll")]
    public static extern void DnsServiceFreeInstance(IntPtr instance);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceRegister(IntPtr request, IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceDeRegister(IntPtr request, IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceBrowse(IntPtr request, IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceBrowseCancel(IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceResolve(IntPtr request, IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern uint DnsServiceResolveCancel(IntPtr cancel);

    [DllImport("dnsapi.dll")]
    public static extern void DnsRecordListFree(IntPtr recordList, int freeType);
}
