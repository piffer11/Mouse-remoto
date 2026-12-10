namespace ComandoPC.Protocol;

/// <summary>Lista fechada de tipos de mensagem (campo "t" do envelope).</summary>
public static class MessageTypes
{
    // Handshake / sessão
    public const string Hello = "hello";
    public const string Auth = "auth";
    public const string AuthOk = "auth.ok";
    public const string AuthFail = "auth.fail";
    public const string PairBegin = "pair.begin";
    public const string PairReady = "pair.ready";
    public const string PairRequest = "pair.request";
    public const string PairOk = "pair.ok";
    public const string Ping = "ping";
    public const string Pong = "pong";
    public const string Bye = "bye";
    public const string Error = "error";

    // Mouse
    public const string MouseMove = "mouse.move";
    public const string MouseButton = "mouse.button";
    public const string MouseScroll = "mouse.scroll";

    // Teclado
    public const string KeyText = "key.text";
    public const string KeyPress = "key.press";
    public const string KeyDown = "key.down";
    public const string KeyUp = "key.up";
    /// <summary>Caractere enviado como a tecla física do layout atual do PC (ex.: "&gt;" = Shift+ponto no ABNT2).</summary>
    public const string KeyChar = "key.char";

    // Sistema
    public const string SystemPower = "system.power";
}

/// <summary>Códigos de erro enviados em <see cref="MessageTypes.Error"/> e <see cref="MessageTypes.AuthFail"/>.</summary>
public static class ErrorCodes
{
    public const string Malformed = "malformed";
    public const string FrameTooLarge = "frame_too_large";
    public const string UnsupportedVersion = "unsupported_version";
    public const string UnknownType = "unknown_type";
    public const string InvalidPayload = "invalid_payload";
    public const string Unauthorized = "unauthorized";
    public const string ExecutionFailed = "execution_failed";
    public const string HandshakeTimeout = "handshake_timeout";

    // Motivos de auth.fail
    public const string UnknownDevice = "unknown_device";
    public const string InvalidCredentials = "invalid_credentials";
    public const string NoActiveCode = "no_active_code";
    public const string InvalidCode = "invalid_code";
    public const string CodeExpired = "code_expired";
    public const string TooManyAttempts = "too_many_attempts";
    public const string RateLimited = "rate_limited";
    public const string Denied = "denied";

    // Comandos
    public const string UnmappedChar = "unmapped_char";
    public const string PowerDisabled = "power_disabled";
}
