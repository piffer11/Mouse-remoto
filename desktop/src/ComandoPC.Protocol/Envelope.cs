using System.Text.Json;
using System.Text.Json.Serialization;

namespace ComandoPC.Protocol;

/// <summary>Envelope de toda mensagem: <c>{ "v": 1, "id": 42, "t": "mouse.move", "p": { ... } }</c>.</summary>
public sealed record Envelope
{
    [JsonPropertyName("v")] public int V { get; init; } = ProtocolConstants.Version;
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("t")] public string T { get; init; } = "";
    [JsonPropertyName("p")] public JsonElement? P { get; init; }
}

/// <summary>Erro de protocolo: a mensagem é rejeitada e o código é devolvido ao remetente.</summary>
public sealed class ProtocolException(string code, string? detail = null)
    : Exception(detail is null ? code : $"{code}: {detail}")
{
    public string Code { get; } = code;
}

/// <summary>Carga útil que sabe validar a si mesma. Retorna null quando válida, ou a descrição do problema.</summary>
public interface IValidatablePayload
{
    string? Validate();
}

/// <summary>Serialização e validação centralizadas do protocolo.</summary>
public static class ProtocolJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        MaxDepth = 8,
    };

    public static byte[] Serialize<TPayload>(long id, string type, TPayload? payload)
    {
        var element = payload is null ? (JsonElement?)null : JsonSerializer.SerializeToElement(payload, Options);
        return JsonSerializer.SerializeToUtf8Bytes(new Envelope { Id = id, T = type, P = element }, Options);
    }

    public static byte[] Serialize(long id, string type) => Serialize<object>(id, type, null);

    /// <summary>Converte bytes recebidos em envelope, validando estrutura e versão.</summary>
    public static Envelope ParseEnvelope(ReadOnlySpan<byte> utf8)
    {
        Envelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<Envelope>(utf8, Options);
        }
        catch (JsonException ex)
        {
            throw new ProtocolException(ErrorCodes.Malformed, ex.Message);
        }

        if (envelope is null || string.IsNullOrWhiteSpace(envelope.T) || envelope.T.Length > 64)
            throw new ProtocolException(ErrorCodes.Malformed, "envelope inválido");
        if (envelope.V != ProtocolConstants.Version)
            throw new ProtocolException(ErrorCodes.UnsupportedVersion, $"v={envelope.V}");
        if (envelope.Id < 0)
            throw new ProtocolException(ErrorCodes.Malformed, "id negativo");
        return envelope;
    }

    /// <summary>Extrai e valida a carga útil do envelope.</summary>
    public static T GetPayload<T>(Envelope envelope) where T : class, IValidatablePayload
    {
        if (envelope.P is not { ValueKind: JsonValueKind.Object } element)
            throw new ProtocolException(ErrorCodes.InvalidPayload, "carga ausente");

        T? payload;
        try
        {
            payload = element.Deserialize<T>(Options);
        }
        catch (JsonException ex)
        {
            throw new ProtocolException(ErrorCodes.InvalidPayload, ex.Message);
        }

        if (payload is null)
            throw new ProtocolException(ErrorCodes.InvalidPayload, "carga nula");
        var problem = payload.Validate();
        if (problem is not null)
            throw new ProtocolException(ErrorCodes.InvalidPayload, problem);
        return payload;
    }
}
