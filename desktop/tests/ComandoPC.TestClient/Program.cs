using System.Text;
using ComandoPC.Platform.Windows.Discovery;
using ComandoPC.Protocol;
using ComandoPC.Protocol.Client;
using ComandoPC.TestClient;

Console.OutputEncoding = Encoding.UTF8;
Console.InputEncoding = Encoding.UTF8;
var timeout = TimeSpan.FromSeconds(10);

try
{
    return await RunAsync();
}
catch (RemoteRejectedException ex)
{
    Console.WriteLine($"O PC recusou: {ex.Reason}" + (ex.RetryAfterSeconds > 0 ? $" (tente de novo em {ex.RetryAfterSeconds}s)" : ""));
    return 3;
}
catch (Exception ex) when (ex is IOException or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException or TimeoutException)
{
    Console.WriteLine($"Falha de conexão: {ex.Message}");
    return 4;
}

async Task<int> RunAsync()
{
switch (args.FirstOrDefault())
{
    case "selftest":
        return await SelfTest.RunAsync();

    case "discover":
    {
        Console.WriteLine("Procurando computadores ComandoPC na rede (4 s)…");
        var found = await MdnsBrowser.BrowseAsync(TimeSpan.FromSeconds(4));
        foreach (var s in found)
            Console.WriteLine($"- {s.InstanceName} → {s.HostName} {s.Address}:{s.Port}  id={s.Txt.GetValueOrDefault("id")} fp={s.Txt.GetValueOrDefault("fp")}");
        if (found.Count == 0) Console.WriteLine("Nenhum encontrado.");
        return 0;
    }

    case "pair" when args.Length >= 2:
    {
        var host = args[1];
        var port = args.Length >= 3 ? int.Parse(args[2]) : ProtocolConstants.DefaultPort;
        await using var client = await ProtocolClient.ConnectAsync(host, port, null, timeout);
        Console.WriteLine($"Conectado a \"{client.Hello.Name}\". Certificado: {Proofs.FormatFingerprint(client.ServerFingerprint)}");
        var ready = await client.BeginPairingAsync(timeout);
        Console.Write($"Digite o código exibido no PC (válido por {ready.ExpiresInSeconds}s): ");
        ClientCredentials credentials;
        while (true)
        {
            var code = Console.ReadLine()?.Trim() ?? "";
            Console.WriteLine("Aguardando a confirmação no PC…");
            try
            {
                credentials = await client.PairAsync(PairingMethods.Code, Proofs.PairingKeyFromCode(code),
                    $"{Environment.MachineName} (cliente de teste)", TimeSpan.FromSeconds(90));
                break;
            }
            catch (RemoteRejectedException ex) when (ex.Reason == ErrorCodes.InvalidCode)
            {
                Console.Write("Código incorreto. Digite novamente: "); // a conexão continua aberta
            }
        }
        CredentialFile.Save(credentials, host, port);
        Console.WriteLine($"Pareado. Dispositivo {credentials.DeviceId}. Credenciais salvas (DPAPI).");
        return 0;
    }

    case "connect":
    {
        var saved = CredentialFile.Load();
        if (saved is null) { Console.WriteLine("Nenhuma credencial salva. Use: pair <host> [porta]"); return 1; }
        var (credentials, host, port) = saved.Value;
        await using var client = await ProtocolClient.ConnectAsync(args.ElementAtOrDefault(1) ?? host, port, credentials.Fingerprint, timeout);
        await client.AuthenticateAsync(credentials, timeout);
        client.StartHeartbeat(TimeSpan.FromSeconds(2));
        Console.WriteLine($"Autenticado em \"{client.Hello.Name}\" sem código. Comandos: move dx dy | click left|right|middle | " +
                          "scroll dy | type texto | press tecla [mods...] | down tecla | up tecla | ping | sair");
        _ = Task.Run(async () =>
        {
            try { while (true) Console.WriteLine($"<< {(await client.ReceiveAsync(Timeout.InfiniteTimeSpan)).T}"); }
            catch (Exception ex) { Console.WriteLine($"Conexão encerrada: {ex.Message}"); }
        });

        while (Console.ReadLine() is { } line && line != "sair")
        {
            var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            var rest = parts.ElementAtOrDefault(1) ?? "";
            var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            try
            {
                switch (parts[0])
                {
                    case "move": await client.SendAsync(MessageTypes.MouseMove, new MouseMovePayload(double.Parse(words[0]), double.Parse(words[1]))); break;
                    case "click": await client.SendAsync(MessageTypes.MouseButton, new MouseButtonPayload(words[0], ButtonActions.Click)); break;
                    case "scroll": await client.SendAsync(MessageTypes.MouseScroll, new MouseScrollPayload(0, double.Parse(words[0]))); break;
                    case "type": await client.SendAsync(MessageTypes.KeyText, new KeyTextPayload(rest)); break;
                    case "press": await client.SendAsync(MessageTypes.KeyPress, new KeyPressPayload(words[0], words.Skip(1).ToArray())); break;
                    case "down": await client.SendAsync(MessageTypes.KeyDown, new KeyStatePayload(words[0])); break;
                    case "up": await client.SendAsync(MessageTypes.KeyUp, new KeyStatePayload(words[0])); break;
                    case "ping": Console.WriteLine($"{(await client.PingAsync(timeout)).TotalMilliseconds:0.0} ms"); break;
                    default: Console.WriteLine("Comando desconhecido."); break;
                }
            }
            catch (Exception ex) { Console.WriteLine($"Erro: {ex.Message}"); }
        }
        return 0;
    }

    default:
        Console.WriteLine("""
            Cliente de teste do ComandoPC (simula o iPhone).
              selftest              autoteste ponta a ponta local (servidor + cliente, efeitos reais no Windows)
              discover              procura PCs anunciados na rede (mDNS)
              pair <host> [porta]   pareia com o PC usando o código exibido na tela
              connect [host]        conecta com as credenciais salvas e abre um console de comandos
            """);
        return 2;
}
}
