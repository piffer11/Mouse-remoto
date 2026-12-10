using ComandoPC.Protocol;

namespace ComandoPC.Server;

/// <summary>Associa cada tipo de mensagem ao executor responsável. Novos módulos = novos handlers.</summary>
public sealed class CommandRouter
{
    private static readonly HashSet<string> Reserved =
    [
        MessageTypes.Hello, MessageTypes.Auth, MessageTypes.AuthOk, MessageTypes.AuthFail,
        MessageTypes.PairBegin, MessageTypes.PairReady, MessageTypes.PairRequest, MessageTypes.PairOk,
        MessageTypes.Ping, MessageTypes.Pong, MessageTypes.Bye, MessageTypes.Error,
    ];

    private readonly Dictionary<string, ICommandHandler> _handlers = new(StringComparer.Ordinal);

    public CommandRouter(IEnumerable<ICommandHandler> handlers)
    {
        foreach (var handler in handlers)
        {
            foreach (var type in handler.MessageTypes)
            {
                if (Reserved.Contains(type))
                    throw new ArgumentException($"O tipo '{type}' é reservado ao protocolo de sessão.");
                if (!_handlers.TryAdd(type, handler))
                    throw new ArgumentException($"O tipo '{type}' tem mais de um handler.");
            }
        }
    }

    public IReadOnlyCollection<string> SupportedTypes => _handlers.Keys;

    public bool TryGetHandler(string type, out ICommandHandler handler) => _handlers.TryGetValue(type, out handler!);
}
