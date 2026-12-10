using System.Diagnostics;
using System.Net;
using System.Text;
using ComandoPC.Platform.Windows.Discovery;
using ComandoPC.Platform.Windows.Input;
using ComandoPC.Platform.Windows.Storage;
using ComandoPC.Protocol;
using ComandoPC.Protocol.Client;
using ComandoPC.Server;

namespace ComandoPC.TestClient;

/// <summary>
/// Autoteste ponta a ponta no Windows: servidor real (TLS, DPAPI, mDNS, SendInput) + cliente que fala o protocolo
/// como o iPhone. Confere os efeitos reais (posição do cursor, texto digitado, cliques, estado das teclas).
/// O servidor escuta só em loopback, para não exigir regra de firewall.
/// </summary>
internal sealed class SelfTest
{
    private enum Outcome { Pass, Fail, Skip }

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const int VkLShift = 0xA0;
    private const int VkLControl = 0xA2;

    private readonly List<(string Name, Outcome Outcome, string Detail)> _results = [];

    public static Task<int> RunAsync() => new SelfTest().ExecuteAsync();

    private async Task<int> ExecuteAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "ComandoPC.SelfTest-" + Guid.NewGuid().ToString("N")[..8]);
        var paths = new AppPaths(root);
        using var log = new JsonLinesEventLog(paths.Logs, ComandoPC.Server.LogLevel.Debug);
        var identity = PersistentServerIdentity.LoadOrCreate(paths.Identity, log);
        var devices = new DpapiDeviceStore(paths.Devices, log);
        var injector = new InputInjector();
        var options = new ServerOptions
        {
            Port = 0, ListenAddress = IPAddress.Loopback, ServerName = "ComandoPC-Autoteste",
            PairBeginInterval = TimeSpan.Zero,
        };
        var pairing = new PairingManager(options);
        var server = new RemoteControlServer(options, identity, devices, pairing, new AutoApprover(),
            [new MouseCommandHandler(injector), new KeyboardCommandHandler(injector)], new WindowsHeldInputReleaser(injector), log);
        using var advertiser = new MdnsAdvertiser(log);
        var originalCursor = InputInjector.CursorPosition();
        TestTargetWindow? target = null;
        ClientCredentials? credentials = null;
        ProtocolClient? client = null;

        Console.WriteLine($"Autoteste ComandoPC — dados temporários em {root}");
        try
        {
            server.Start();
            Record("Serviço inicia e escuta", server.State == ServerState.Running ? Outcome.Pass : Outcome.Fail,
                server.State == ServerState.Running ? $"porta {server.BoundPort}" : server.LastError ?? "");
            if (server.State != ServerState.Running) return Report();
            var port = server.BoundPort;

            await Step("Descoberta mDNS (Bonjour)", async () =>
            {
                advertiser.Register($"ComandoPC-Autoteste-{identity.ServerId.ToString()[..4]}", port, identity.ServerId, identity.Fingerprint);
                var found = await MdnsBrowser.BrowseAsync(TimeSpan.FromSeconds(4));
                var self = found.FirstOrDefault(s => s.Txt.GetValueOrDefault("id") == identity.ServerId.ToString());
                if (self is null) return Fail($"não encontrado ({found.Count} serviço(s) na rede; status do registro {advertiser.LastStatus})");
                return self.Port == port
                    ? Pass($"\"{self.InstanceName}\" em {self.HostName}:{self.Port}, TXT fp={self.Txt.GetValueOrDefault("fp")}")
                    : Fail($"porta anunciada {self.Port} ≠ {port}");
            });

            await Step("Pareamento com código incorreto é recusado", async () =>
            {
                await using var c = await ProtocolClient.ConnectAsync("127.0.0.1", port, null, Timeout);
                await c.BeginPairingAsync(Timeout);
                var wrong = pairing.Current!.Code == "000000" ? "000001" : "000000";
                try
                {
                    await c.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(wrong), "Intruso", Timeout);
                    return Fail("aceitou código errado");
                }
                catch (RemoteRejectedException ex) when (ex.Reason == ErrorCodes.InvalidCode)
                {
                    return Pass($"recusado ({ex.Reason}); tentativas restantes: {pairing.Current?.AttemptsLeft}");
                }
            });

            await Step("Primeiro pareamento por código", async () =>
            {
                await using var c = await ProtocolClient.ConnectAsync("127.0.0.1", port, null, Timeout);
                var ready = await c.BeginPairingAsync(Timeout);
                var code = pairing.Current!.Code; // o usuário leria este código na tela do PC
                credentials = await c.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(code), "iPhone (autoteste)", Timeout);
                return credentials.Fingerprint.SequenceEqual(identity.Fingerprint) && pairing.Current is null
                    ? Pass($"dispositivo {credentials.DeviceId.ToString()[..8]}…, código válido por {ready.ExpiresInSeconds}s, consumido após uso")
                    : Fail("fingerprint divergente ou código não consumido");
            });
            if (credentials is null) return Report();

            Step("Dispositivo autorizado persiste cifrado em disco", () =>
            {
                var reloaded = new DpapiDeviceStore(paths.Devices, log).Find(credentials.DeviceId);
                var raw = File.ReadAllBytes(paths.Devices);
                var secretB64 = Encoding.ASCII.GetBytes(Convert.ToBase64String(credentials.DeviceSecret));
                var plainLeak = raw.AsSpan().IndexOf(secretB64) >= 0 || raw.AsSpan().IndexOf("iPhone"u8) >= 0;
                return reloaded is null ? Fail("não encontrado após recarregar")
                    : plainLeak ? Fail("segredo ou nome legível no arquivo")
                    : Pass($"recarregado do disco; arquivo de {raw.Length} bytes sem texto legível (DPAPI)");
            });

            await Step("Reconexão sem código (credencial + certificado fixado)", async () =>
            {
                client = await ProtocolClient.ConnectAsync("127.0.0.1", port, credentials.Fingerprint, Timeout);
                var ok = await client.AuthenticateAsync(credentials, Timeout);
                client.StartHeartbeat(TimeSpan.FromSeconds(2));
                return Pass($"autenticado em \"{ok.ServerName}\"");
            });

            await Step("Dispositivo não autorizado é recusado", async () =>
            {
                await using var c = await ProtocolClient.ConnectAsync("127.0.0.1", port, identity.Fingerprint, Timeout);
                try
                {
                    await c.AuthenticateAsync(credentials with { DeviceId = Guid.NewGuid() }, Timeout);
                    return Fail("aceitou dispositivo desconhecido");
                }
                catch (RemoteRejectedException ex) { return Pass($"recusado ({ex.Reason})"); }
            });

            await Step("Latência (100 pings, TLS loopback)", async () =>
            {
                var samples = new List<double>();
                for (var i = 0; i < 100; i++) samples.Add((await client!.PingAsync(Timeout)).TotalMilliseconds);
                samples.Sort();
                return Pass($"média {samples.Average():0.00} ms · p95 {samples[94]:0.00} ms · máx {samples[^1]:0.00} ms");
            });

            await Step("Movimento do cursor", async () =>
            {
                // Começa no centro da tela principal: perto da borda entre monitores o Windows pode desviar o cursor.
                var screen = System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
                NativeTestHelpers.SetCursorPos(screen.Left + screen.Width / 2, screen.Top + screen.Height / 2);
                await Task.Delay(50);
                var before = InputInjector.CursorPosition();
                await client!.SendAsync(MessageTypes.MouseMove, new MouseMovePayload(60, 40));
                var after = await WaitForAsync(() => InputInjector.CursorPosition(), p => p != before);
                NativeTestHelpers.SetCursorPos(originalCursor.X, originalCursor.Y);
                return after.X > before.X && after.Y > before.Y
                    ? Pass($"({before.X},{before.Y}) → ({after.X},{after.Y})")
                    : Fail($"cursor não se moveu como esperado: ({before.X},{before.Y}) → ({after.X},{after.Y})");
            });

            target = TestTargetWindow.Open();
            var foreground = target.FocusText();
            const string skipReason = "a janela de teste não ficou em primeiro plano (o Windows bloqueou); entrada não enviada para não atingir outro programa";

            await Step("Cliques esquerdo, direito e central + segurar/soltar", async () =>
            {
                if (!foreground) return Skip(skipReason);
                var (x, y) = target.ClickAreaCenter();
                NativeTestHelpers.SetCursorPos(x, y);
                await Task.Delay(100);
                if (!target.IsForeground) return Skip(skipReason);
                if (!target.IsCursorOverClickArea()) return Skip("o cursor não ficou sobre a área de cliques; cliques não enviados");
                foreach (var button in new[] { MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle })
                    await client!.SendAsync(MessageTypes.MouseButton, new MouseButtonPayload(button, ButtonActions.Click));
                await client!.SendAsync(MessageTypes.MouseButton, new MouseButtonPayload(MouseButtons.Left, ButtonActions.Down));
                await client.SendAsync(MessageTypes.MouseButton, new MouseButtonPayload(MouseButtons.Left, ButtonActions.Up));
                await WaitForAsync(() => target.MouseEvents.Count, n => n >= 8);
                var events = string.Join(" ", target.MouseEvents);
                const string expected = "down:Left up:Left down:Right up:Right down:Middle up:Middle down:Left up:Left";
                return events == expected ? Pass(events) : Fail($"recebido: {events}");
            });

            await Step("Digitação em português (acentos, símbolos, Enter, Tab)", async () =>
            {
                if (!target.FocusText()) return Skip(skipReason);
                const string text = "Olá, ação! Coração: ç Ç ã õ é ê à ü — 100% ✓ €\nlinha 2\tfim";
                await client!.SendAsync(MessageTypes.KeyText, new KeyTextPayload(text));
                var typed = await WaitForAsync(() => target.Text, t => t.Length >= text.Length);
                return typed == text ? Pass($"\"{typed.Replace("\n", "⏎").Replace("\t", "⇥")}\"") : Fail($"recebido \"{typed}\"");
            });

            await Step("Teclas especiais e atalhos (Backspace, Ctrl+A, Home)", async () =>
            {
                if (!target.IsForeground) return Skip(skipReason);
                for (var i = 0; i < 3; i++) await client!.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("backspace", null));
                var afterBackspace = await WaitForAsync(() => target.Text, t => t.EndsWith('\t'));
                await client!.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("a", [KeyNames.Ctrl]));
                await client.SendAsync(MessageTypes.KeyText, new KeyTextPayload("Z"));
                await client.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("home", null));
                await client.SendAsync(MessageTypes.KeyText, new KeyTextPayload("A"));
                var final = await WaitForAsync(() => target.Text, t => t == "AZ");
                return afterBackspace.EndsWith("linha 2\t") && final == "AZ"
                    ? Pass("Backspace×3 apagou \"fim\"; Ctrl+A + \"Z\" substituiu tudo; Home + \"A\" → \"AZ\"")
                    : Fail($"após backspace: \"{afterBackspace}\"; final: \"{final}\"");
            });

            await Step("Teclas auxiliares: teclado numérico e operadores", async () =>
            {
                if (!target.IsForeground) return Skip(skipReason);
                await client!.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("end", null));
                foreach (var key in new[] { "num1", "num2", "numadd", "num3", "nummultiply", "numdecimal", "numsubtract", "numdivide", "num0" })
                    await client.SendAsync(MessageTypes.KeyPress, new KeyPressPayload(key, null));
                var typed = await WaitForAsync(() => target.Text, t => t.Length >= 11);
                // A tecla decimal do teclado numérico produz "," ou "." conforme o idioma do Windows.
                return typed is "AZ12+3*,-/0" or "AZ12+3*.-/0" ? Pass($"\"{typed}\"") : Fail($"recebido \"{typed}\"");
            });

            await Step("Caracteres pela tecla física do layout do PC (key.char)", async () =>
            {
                if (!target.IsForeground) return Skip(skipReason);
                await client!.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("a", [KeyNames.Ctrl]));
                const string chars = "><?@][=/";
                foreach (var c in chars)
                    await client.SendAsync(MessageTypes.KeyChar, new KeyCharPayload(c.ToString(), null));
                var typed = await WaitForAsync(() => target.Text, t => !t.StartsWith("AZ", StringComparison.Ordinal) && t.Length >= chars.Length);
                return typed == chars
                    ? Pass($"\"{typed}\" digitado com as teclas reais (Shift/AltGr quando o layout exige)")
                    : Fail($"recebido \"{typed}\"");
            });

            await Step("Modificadora travada pelo app (Ctrl preso + A, depois solto)", async () =>
            {
                if (!target.IsForeground) return Skip(skipReason);
                await client!.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Ctrl));
                var held = await WaitForAsync(() => NativeTestHelpers.IsKeyDown(VkLControl), down => down);
                await client.SendAsync(MessageTypes.KeyPress, new KeyPressPayload("a", [KeyNames.Ctrl])); // Ctrl já preso não é repetido
                await client.SendAsync(MessageTypes.KeyUp, new KeyStatePayload(KeyNames.Ctrl));
                var releasedCtrl = await WaitForAsync(() => !NativeTestHelpers.IsKeyDown(VkLControl), up => up);
                await client.SendAsync(MessageTypes.KeyText, new KeyTextPayload("OK"));
                var typed = await WaitForAsync(() => target.Text, t => t == "OK");
                return held && releasedCtrl && typed == "OK"
                    ? Pass("Ctrl preso + A selecionou tudo; Ctrl solto; \"OK\" substituiu o texto")
                    : Fail($"preso={held}, solto={releasedCtrl}, texto=\"{typed}\"");
            });

            await Step("Tecla presa é solta quando a conexão cai", async () =>
            {
                if (!target.IsForeground) return Skip(skipReason);
                await client!.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(KeyNames.Shift));
                var pressed = await WaitForAsync(() => NativeTestHelpers.IsKeyDown(VkLShift), down => down);
                client.Abort(); // simula perda de Wi-Fi no meio de uma combinação
                await client.DisposeAsync();
                client = null;
                var released = await WaitForAsync(() => !NativeTestHelpers.IsKeyDown(VkLShift), up => up);
                return pressed && released
                    ? Pass("Shift pressionado pelo celular; após a queda, o PC soltou a tecla sozinho")
                    : Fail($"pressionado={pressed}, solto depois da queda={released}");
            });

            await Step("Revogação encerra a sessão e bloqueia reconexão", async () =>
            {
                await using var c = await ProtocolClient.ConnectAsync("127.0.0.1", port, credentials.Fingerprint, Timeout);
                await c.AuthenticateAsync(credentials, Timeout);
                await WaitForAsync(() => server.Sessions.Count, n => n == 1);
                devices.Remove(credentials.DeviceId);
                var closed = await WaitForAsync(() => server.Sessions.Count, n => n == 0);
                await using var again = await ProtocolClient.ConnectAsync("127.0.0.1", port, credentials.Fingerprint, Timeout);
                try
                {
                    await again.AuthenticateAsync(credentials, Timeout);
                    return Fail("reconectou após revogação");
                }
                catch (RemoteRejectedException ex)
                {
                    return closed == 0 ? Pass($"sessão encerrada; nova tentativa recusada ({ex.Reason})") : Fail("sessão não encerrada");
                }
            });
        }
        catch (Exception ex)
        {
            Record("Execução do autoteste", Outcome.Fail, ex.ToString());
        }
        finally
        {
            injector.KeyUp(KeyNames.Shift); // segurança: nunca deixar Shift preso
            target?.Dispose();
            if (client is not null) await client.DisposeAsync();
            advertiser.Unregister();
            await server.DisposeAsync();
            NativeTestHelpers.SetCursorPos(originalCursor.X, originalCursor.Y);
            try { Directory.Delete(root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        return Report();
    }

    // ---------- Infraestrutura ----------

    private static (Outcome, string) Pass(string detail) => (Outcome.Pass, detail);
    private static (Outcome, string) Fail(string detail) => (Outcome.Fail, detail);
    private static (Outcome, string) Skip(string detail) => (Outcome.Skip, detail);

    private async Task Step(string name, Func<Task<(Outcome, string)>> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var (outcome, detail) = await body();
            Record(name, outcome, $"{detail} [{sw.ElapsedMilliseconds} ms]");
        }
        catch (Exception ex)
        {
            Record(name, Outcome.Fail, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private void Step(string name, Func<(Outcome, string)> body) => Step(name, () => Task.FromResult(body())).GetAwaiter().GetResult();

    private void Record(string name, Outcome outcome, string detail)
    {
        _results.Add((name, outcome, detail));
        Console.ForegroundColor = outcome switch { Outcome.Pass => ConsoleColor.Green, Outcome.Fail => ConsoleColor.Red, _ => ConsoleColor.Yellow };
        Console.Write(outcome switch { Outcome.Pass => "[PASSOU] ", Outcome.Fail => "[FALHOU] ", _ => "[PULADO] " });
        Console.ResetColor();
        Console.WriteLine($"{name} — {detail}");
    }

    private int Report()
    {
        var passed = _results.Count(r => r.Outcome == Outcome.Pass);
        var failed = _results.Count(r => r.Outcome == Outcome.Fail);
        var skipped = _results.Count(r => r.Outcome == Outcome.Skip);
        Console.WriteLine();
        Console.WriteLine($"Resultado: {passed} passaram, {failed} falharam, {skipped} pulados.");
        return failed == 0 ? 0 : 1;
    }

    private static async Task<T> WaitForAsync<T>(Func<T> probe, Func<T, bool> done, int timeoutMs = 3000)
    {
        var sw = Stopwatch.StartNew();
        var value = probe();
        while (!done(value) && sw.ElapsedMilliseconds < timeoutMs)
        {
            await Task.Delay(20);
            value = probe();
        }
        return value;
    }

    private sealed class AutoApprover : IPairingApprover
    {
        public Task<bool> ApproveAsync(string deviceName, IPAddress remoteAddress, CancellationToken ct) => Task.FromResult(true);
    }
}
