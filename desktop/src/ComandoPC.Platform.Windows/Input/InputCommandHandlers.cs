using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Platform.Windows.Input;

/// <summary>Comandos de mouse: movimento, botões (incluindo segurar para arrastar) e rolagem.</summary>
public sealed class MouseCommandHandler(InputInjector injector) : ICommandHandler
{
    public IReadOnlyCollection<string> MessageTypes { get; } =
        [Protocol.MessageTypes.MouseMove, Protocol.MessageTypes.MouseButton, Protocol.MessageTypes.MouseScroll];

    public ValueTask HandleAsync(CommandContext context, CancellationToken ct)
    {
        var envelope = context.Envelope;
        switch (envelope.T)
        {
            case Protocol.MessageTypes.MouseMove:
                var move = ProtocolJson.GetPayload<MouseMovePayload>(envelope);
                injector.MoveRelative(move.Dx, move.Dy);
                break;

            case Protocol.MessageTypes.MouseScroll:
                var scroll = ProtocolJson.GetPayload<MouseScrollPayload>(envelope);
                injector.Scroll(scroll.Dy, scroll.Dx);
                break;

            case Protocol.MessageTypes.MouseButton:
                HandleButton(ProtocolJson.GetPayload<MouseButtonPayload>(envelope), context.Session.HeldInputs);
                break;
        }
        return ValueTask.CompletedTask;
    }

    private void HandleButton(MouseButtonPayload payload, HeldInputTracker held)
    {
        var input = new HeldInput(HeldInputKind.MouseButton, payload.Button);
        switch (payload.Action)
        {
            case ButtonActions.Click:
                injector.Click(payload.Button, 1);
                break;
            case ButtonActions.DoubleClick:
                injector.Click(payload.Button, 2);
                break;
            case ButtonActions.Down:
                injector.Button(payload.Button, down: true);
                held.Pressed(input);
                break;
            case ButtonActions.Up:
                injector.Button(payload.Button, down: false);
                held.Released(input);
                break;
        }
    }
}

/// <summary>Comandos de teclado: texto Unicode, teclas com modificadoras e teclas presas.</summary>
public sealed class KeyboardCommandHandler(InputInjector injector) : ICommandHandler
{
    public IReadOnlyCollection<string> MessageTypes { get; } =
        [Protocol.MessageTypes.KeyText, Protocol.MessageTypes.KeyPress, Protocol.MessageTypes.KeyDown, Protocol.MessageTypes.KeyUp,
         Protocol.MessageTypes.KeyChar];

    public ValueTask HandleAsync(CommandContext context, CancellationToken ct)
    {
        var envelope = context.Envelope;
        var held = context.Session.HeldInputs;
        switch (envelope.T)
        {
            case Protocol.MessageTypes.KeyText:
                injector.TypeText(ProtocolJson.GetPayload<KeyTextPayload>(envelope).Text);
                break;

            case Protocol.MessageTypes.KeyPress:
                var press = ProtocolJson.GetPayload<KeyPressPayload>(envelope);
                // Modificadoras já presas pela sessão (ex.: Ctrl travado no app) não são pressionadas de novo.
                var mods = (press.Mods ?? []).Where(m => !held.IsHeld(new HeldInput(HeldInputKind.Key, m))).ToList();
                injector.Press(press.Key, mods);
                break;

            case Protocol.MessageTypes.KeyChar:
                var keyChar = ProtocolJson.GetPayload<KeyCharPayload>(envelope);
                if (!injector.PressChar(keyChar.Text[0], keyChar.Mods ?? [], m => held.IsHeld(new HeldInput(HeldInputKind.Key, m))))
                    throw new ProtocolException(ErrorCodes.UnmappedChar, keyChar.Text);
                break;

            case Protocol.MessageTypes.KeyDown:
                var down = ProtocolJson.GetPayload<KeyStatePayload>(envelope).Key;
                injector.KeyDown(down);
                held.Pressed(new HeldInput(HeldInputKind.Key, down));
                break;

            case Protocol.MessageTypes.KeyUp:
                var up = ProtocolJson.GetPayload<KeyStatePayload>(envelope).Key;
                injector.KeyUp(up);
                held.Released(new HeldInput(HeldInputKind.Key, up));
                break;
        }
        return ValueTask.CompletedTask;
    }
}

/// <summary>Solta no Windows as teclas/botões que uma sessão deixou pressionados.</summary>
public sealed class WindowsHeldInputReleaser(InputInjector injector) : IHeldInputReleaser
{
    public void Release(HeldInput input)
    {
        if (input.Kind == HeldInputKind.Key) injector.KeyUp(input.Name);
        else injector.Button(input.Name, down: false);
    }
}
