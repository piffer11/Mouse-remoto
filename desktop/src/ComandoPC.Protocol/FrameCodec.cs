using System.Buffers.Binary;

namespace ComandoPC.Protocol;

/// <summary>Quadros: 4 bytes big-endian com o tamanho, seguidos do JSON UTF-8.</summary>
public static class FrameCodec
{
    /// <summary>Lê um quadro. Retorna null se a conexão foi encerrada limpa entre quadros.</summary>
    public static async Task<byte[]?> ReadAsync(Stream stream, CancellationToken ct, int maxBytes = ProtocolConstants.MaxFrameBytes)
    {
        var header = new byte[4];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct).ConfigureAwait(false);
        if (read == 0) return null;
        if (read < header.Length) throw new EndOfStreamException("cabeçalho incompleto");

        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > maxBytes)
            throw new ProtocolException(ErrorCodes.FrameTooLarge, $"tamanho {length}");

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, ct).ConfigureAwait(false);
        return body;
    }

    /// <summary>Escreve um quadro numa única operação (cabeçalho + corpo).</summary>
    public static async Task WriteAsync(Stream stream, ReadOnlyMemory<byte> body, CancellationToken ct)
    {
        if (body.Length is 0 or > ProtocolConstants.MaxFrameBytes)
            throw new ProtocolException(ErrorCodes.FrameTooLarge, $"tamanho {body.Length}");

        var frame = new byte[body.Length + 4];
        BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
        body.CopyTo(frame.AsMemory(4));
        await stream.WriteAsync(frame, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }
}
