using System.Collections.Concurrent;
using System.Net;
using System.Runtime.InteropServices;
using ComandoPC.Protocol;
using static ComandoPC.Platform.Windows.Discovery.DnsSdNative;

namespace ComandoPC.Platform.Windows.Discovery;

/// <summary>Serviço encontrado na rede.</summary>
public sealed record DiscoveredService(string InstanceName, string HostName, IPAddress? Address, int Port, IReadOnlyDictionary<string, string> Txt);

/// <summary>
/// Procura computadores ComandoPC na rede (o mesmo que o iPhone faz com NWBrowser).
/// Usado pelo cliente de teste e pelo diagnóstico para validar o anúncio sem precisar do celular.
/// </summary>
public static class MdnsBrowser
{
    public static async Task<IReadOnlyList<DiscoveredService>> BrowseAsync(TimeSpan duration, CancellationToken ct = default)
    {
        var instanceNames = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        BrowseCallback callback = (status, _, records) =>
        {
            if (status != 0 || records == IntPtr.Zero) return;
            try
            {
                for (var p = records; p != IntPtr.Zero;)
                {
                    var record = Marshal.PtrToStructure<DnsRecordHeader>(p);
                    if (record.Type == DnsTypePtr && record.DataPtrNameHost != IntPtr.Zero)
                        instanceNames.TryAdd(Marshal.PtrToStringUni(record.DataPtrNameHost)!, 0);
                    p = record.Next;
                }
            }
            finally
            {
                DnsRecordListFree(records, DnsFreeRecordList);
            }
        };

        var queryName = Marshal.StringToHGlobalUni($"{ProtocolConstants.ServiceType}.local");
        var request = Marshal.AllocHGlobal(Marshal.SizeOf<BrowseRequest>());
        var cancel = Marshal.AllocHGlobal(Marshal.SizeOf<ServiceCancel>());
        try
        {
            Marshal.StructureToPtr(new BrowseRequest
            {
                Version = QueryRequestVersion1,
                QueryName = queryName,
                BrowseCallback = Marshal.GetFunctionPointerForDelegate(callback),
            }, request, false);
            Marshal.StructureToPtr(new ServiceCancel(), cancel, false);

            var status = DnsServiceBrowse(request, cancel);
            if (status != DnsRequestPending) throw new InvalidOperationException($"DnsServiceBrowse falhou: {status}");
            try { await Task.Delay(duration, ct).ConfigureAwait(false); }
            finally { DnsServiceBrowseCancel(cancel); }
        }
        finally
        {
            GC.KeepAlive(callback);
            Marshal.FreeHGlobal(cancel);
            Marshal.FreeHGlobal(request);
            Marshal.FreeHGlobal(queryName);
        }

        var results = new List<DiscoveredService>();
        foreach (var name in instanceNames.Keys)
        {
            var resolved = await ResolveAsync(name, TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
            if (resolved is not null) results.Add(resolved);
        }
        return results;
    }

    public static async Task<DiscoveredService?> ResolveAsync(string instanceName, TimeSpan timeout, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<DiscoveredService?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ResolveComplete callback = (status, _, instancePtr) =>
        {
            if (status != 0 || instancePtr == IntPtr.Zero) { tcs.TrySetResult(null); return; }
            try { tcs.TrySetResult(ReadInstance(instancePtr)); }
            catch (Exception ex) { tcs.TrySetException(ex); }
            finally { DnsServiceFreeInstance(instancePtr); }
        };

        var queryName = Marshal.StringToHGlobalUni(instanceName);
        var request = Marshal.AllocHGlobal(Marshal.SizeOf<ResolveRequest>());
        var cancel = Marshal.AllocHGlobal(Marshal.SizeOf<ServiceCancel>());
        try
        {
            Marshal.StructureToPtr(new ResolveRequest
            {
                Version = QueryRequestVersion1,
                QueryName = queryName,
                ResolveCompletionCallback = Marshal.GetFunctionPointerForDelegate(callback),
            }, request, false);
            Marshal.StructureToPtr(new ServiceCancel(), cancel, false);

            var status = DnsServiceResolve(request, cancel);
            if (status != DnsRequestPending) return null;
            try
            {
                return await tcs.Task.WaitAsync(timeout, ct).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                DnsServiceResolveCancel(cancel);
                return null;
            }
        }
        finally
        {
            GC.KeepAlive(callback);
            Marshal.FreeHGlobal(cancel);
            Marshal.FreeHGlobal(request);
            Marshal.FreeHGlobal(queryName);
        }
    }

    private static DiscoveredService ReadInstance(IntPtr pointer)
    {
        var instance = Marshal.PtrToStructure<ServiceInstance>(pointer);
        IPAddress? address = null;
        if (instance.Ip4Address != IntPtr.Zero)
            address = new IPAddress(BitConverter.GetBytes(Marshal.ReadInt32(instance.Ip4Address)));

        var txt = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < instance.PropertyCount; i++)
        {
            var key = Marshal.PtrToStringUni(Marshal.ReadIntPtr(instance.Keys, i * IntPtr.Size));
            var value = Marshal.PtrToStringUni(Marshal.ReadIntPtr(instance.Values, i * IntPtr.Size));
            if (key is not null) txt[key] = value ?? "";
        }

        return new DiscoveredService(Marshal.PtrToStringUni(instance.InstanceName) ?? "",
            Marshal.PtrToStringUni(instance.HostName) ?? "", address, instance.Port, txt);
    }
}
