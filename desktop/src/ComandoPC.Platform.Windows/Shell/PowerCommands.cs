using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Platform.Windows.Shell;

/// <summary>Executa uma ação de energia do Windows.</summary>
public interface IPowerController
{
    void Execute(string action);
}

/// <summary>
/// Recebe "system.power" do iPhone. A confirmação acontece no iPhone; aqui o PC só verifica se
/// comandos de energia estão permitidos nas configurações. A ação roda em segundo plano, com um
/// pequeno atraso, para o laço de comandos não ficar parado (suspender só "retorna" ao acordar).
/// </summary>
public sealed class PowerCommandHandler(IPowerController controller, Func<bool> isAllowed, IEventLog log,
    TimeSpan? delay = null) : ICommandHandler
{
    private readonly TimeSpan _delay = delay ?? TimeSpan.FromMilliseconds(400);

    public IReadOnlyCollection<string> MessageTypes { get; } = [Protocol.MessageTypes.SystemPower];

    public ValueTask HandleAsync(CommandContext context, CancellationToken ct)
    {
        var action = ProtocolJson.GetPayload<PowerPayload>(context.Envelope).Action;
        if (!isAllowed())
        {
            log.Warn("power.refused", ("action", action), ("device", context.Session.DeviceName));
            throw new ProtocolException(ErrorCodes.PowerDisabled);
        }

        log.Info("power.requested", ("action", action), ("device", context.Session.DeviceName));
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(_delay).ConfigureAwait(false);
                controller.Execute(action);
            }
            catch (Exception ex)
            {
                log.Error("power.failed", ex, ("action", action));
            }
        });
        return ValueTask.CompletedTask;
    }
}

/// <summary>Ações de energia com as APIs do Windows, sem privilégios administrativos.</summary>
public sealed class WindowsPowerController : IPowerController
{
    public void Execute(string action)
    {
        switch (action)
        {
            case PowerActions.Lock:
                if (!LockWorkStation()) throw new Win32Exception(Marshal.GetLastWin32Error());
                break;
            case PowerActions.Logoff:
                if (!ExitWindowsEx(EwxLogoff, ShutdownReasonPlanned)) throw new Win32Exception(Marshal.GetLastWin32Error());
                break;
            case PowerActions.Sleep:
                // Suspensão (não hibernação). Em PCs com "Modern Standby" o Windows decide o estado de baixo consumo.
                if (!SetSuspendState(false, false, false)) throw new Win32Exception(Marshal.GetLastWin32Error());
                break;
            case PowerActions.Shutdown:
                RunShutdown("/s /t 0");
                break;
            case PowerActions.Restart:
                RunShutdown("/r /t 0");
                break;
            default:
                throw new ProtocolException(ErrorCodes.InvalidPayload, action);
        }
    }

    /// <summary>O shutdown.exe do sistema já habilita o privilégio de desligamento do usuário atual.</summary>
    private static void RunShutdown(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        }) ?? throw new InvalidOperationException("shutdown.exe não iniciou");
        if (process.WaitForExit(10_000) && process.ExitCode != 0)
            throw new InvalidOperationException($"shutdown.exe terminou com código {process.ExitCode}");
    }

    private const uint EwxLogoff = 0x0;
    private const uint ShutdownReasonPlanned = 0x80000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ExitWindowsEx(uint flags, uint reason);

    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);
}
