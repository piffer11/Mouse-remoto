using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ComandoPC.Platform.Windows.Discovery;
using ComandoPC.Platform.Windows.Input;
using ComandoPC.Platform.Windows.Shell;
using ComandoPC.Platform.Windows.Storage;
using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.App;

/// <summary>
/// Raiz de composição e ciclo de vida do serviço: cria os componentes, inicia/para/reinicia
/// o servidor e o anúncio na rede, e expõe o estado para a interface.
/// </summary>
public sealed class AppHost : IAsyncDisposable
{
    private readonly SettingsStore _settingsStore;
    private readonly InputInjector _injector = new();
    private readonly IPairingApprover _approver;

    private AppHost(AppPaths paths, JsonLinesEventLog log, IPairingApprover approver)
    {
        Paths = paths;
        Log = log;
        _approver = approver;
        _settingsStore = new SettingsStore(paths.Settings, log);
        Settings = _settingsStore.Load();
        Identity = PersistentServerIdentity.LoadOrCreate(paths.Identity, log);
        Devices = new DpapiDeviceStore(paths.Devices, log);
        Advertiser = new MdnsAdvertiser(log);
        Pairing = new PairingManager(BuildOptions());
    }

    public static AppHost Create(IPairingApprover approver)
    {
        var paths = AppPaths.Default;
        var log = new JsonLinesEventLog(paths.Logs);
        log.Info("app.starting", ("version", Version));
        return new AppHost(paths, log, approver);
    }

    public static string Version => typeof(AppHost).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    public AppPaths Paths { get; }
    public JsonLinesEventLog Log { get; }
    public AppSettings Settings { get; private set; }
    public ServerIdentity Identity { get; }
    public DpapiDeviceStore Devices { get; }
    public PairingManager Pairing { get; }
    public MdnsAdvertiser Advertiser { get; }
    public RemoteControlServer? Server { get; private set; }

    /// <summary>Estado do serviço, sessões ou anúncio mudaram.</summary>
    public event Action? StatusChanged;

    /// <summary>Um dispositivo autenticou-se (nome).</summary>
    public event Action<string>? DeviceConnected;

    public ServerState State => Server?.State ?? ServerState.Stopped;

    public string StatusText => State switch
    {
        ServerState.Running => Server!.Sessions.Count switch
        {
            0 => $"Ativo · aguardando conexão (porta {Server.BoundPort})",
            1 => $"Conectado: {Server.Sessions.Snapshot[0].DeviceName}",
            var n => $"{n} dispositivos conectados",
        },
        ServerState.Faulted => $"Erro: {Server?.LastError}",
        _ => "Serviço parado",
    };

    public void StartService()
    {
        if (Server is { State: ServerState.Running }) return;
        var options = BuildOptions();
        var server = new RemoteControlServer(options, Identity, Devices, Pairing, _approver,
            [new MouseCommandHandler(_injector), new KeyboardCommandHandler(_injector),
             new PowerCommandHandler(new WindowsPowerController(), () => Settings.AllowPowerCommands, Log)],
            new WindowsHeldInputReleaser(_injector), Log);
        server.StateChanged += RaiseStatusChanged;
        server.Sessions.Changed += OnSessionsChanged;
        Server = server;
        server.Start();

        if (server.State == ServerState.Running)
            Advertiser.Register(options.ServerName, server.BoundPort, Identity.ServerId, Identity.Fingerprint);
        RaiseStatusChanged();
    }

    public async Task StopServiceAsync()
    {
        Advertiser.Unregister();
        if (Server is { } server)
        {
            server.Sessions.Changed -= OnSessionsChanged;
            await server.DisposeAsync();
            server.StateChanged -= RaiseStatusChanged;
            Server = null;
        }
        RaiseStatusChanged();
    }

    public async Task RestartServiceAsync()
    {
        await StopServiceAsync();
        StartService();
    }

    /// <summary>Salva as preferências e reinicia o serviço para aplicá-las (porta e nome).</summary>
    public async Task ApplySettingsAsync(AppSettings settings)
    {
        var restart = settings.Port != Settings.Port || settings.EffectiveName != Settings.EffectiveName;
        _settingsStore.Save(settings);
        Settings = settings;
        Log.Info("settings.saved", ("port", settings.Port), ("restart", restart));
        if (restart && Server is not null) await RestartServiceAsync();
        RaiseStatusChanged();
    }

    /// <summary>Endereços IPv4 de rede local deste PC (para adição manual no iPhone).</summary>
    public static IReadOnlyList<IPAddress> LocalAddresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && NetworkAddressPolicy.IsLocal(a)
                        && !a.ToString().StartsWith("169.254.", StringComparison.Ordinal))
            .Distinct()
            .ToList();

    public string FingerprintText => Proofs.FormatFingerprint(Identity.Fingerprint);

    private ServerOptions BuildOptions() => new()
    {
        Port = Settings.Port,
        ServerName = Settings.EffectiveName,
        AppVersion = Version,
        OsDescription = $"Windows {Environment.OSVersion.Version}",
    };

    private int _lastSessionCount;

    private void OnSessionsChanged()
    {
        var snapshot = Server?.Sessions.Snapshot ?? [];
        if (snapshot.Count > _lastSessionCount && snapshot.Count > 0)
            DeviceConnected?.Invoke(snapshot.OrderByDescending(s => s.ConnectedAt).First().DeviceName);
        _lastSessionCount = snapshot.Count;
        RaiseStatusChanged();
    }

    private void RaiseStatusChanged() => StatusChanged?.Invoke();

    public async ValueTask DisposeAsync()
    {
        await StopServiceAsync();
        Advertiser.Dispose();
        Log.Info("app.stopped");
        Log.Dispose();
    }
}
