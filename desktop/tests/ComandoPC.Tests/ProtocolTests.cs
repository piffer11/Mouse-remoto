using System.Text;
using ComandoPC.Protocol;

namespace ComandoPC.Tests;

public class ProtocolTests
{
    // Vetores fixos: os mesmos valores estão em ios/ComandoPCTests/ProofsTests.swift.
    // Se este teste mudar, o app do iPhone deixa de conseguir parear.
    private static byte[] Seq(int start) => Enumerable.Range(start, 32).Select(i => (byte)i).ToArray();

    [Fact]
    public void Proofs_match_cross_platform_test_vectors()
    {
        var pair = Proofs.Pairing(Proofs.PairingKeyFromCode("123456"), Seq(0), Seq(32), Seq(64));
        var auth = Proofs.Auth(Seq(160), Seq(0), Seq(32));
        Assert.Equal("dbbefd46fc26232c5e402b4dbaf4bc0eceaa3c93dc1d2254708a2677bd65c96c", Convert.ToHexStringLower(pair));
        Assert.Equal("e6a85aa00ca778b33300bc474bd9e8d6345bf8ed4e4c26f3af82c89246c48949", Convert.ToHexStringLower(auth));
    }

    [Fact]
    public async Task Frame_roundtrip_preserves_bytes()
    {
        using var stream = new MemoryStream();
        var body = ProtocolJson.Serialize(7, MessageTypes.MouseMove, new MouseMovePayload(1.5, -2));
        await FrameCodec.WriteAsync(stream, body, CancellationToken.None);
        stream.Position = 0;

        var read = await FrameCodec.ReadAsync(stream, CancellationToken.None);

        Assert.Equal(body, read);
        var envelope = ProtocolJson.ParseEnvelope(read);
        Assert.Equal(7, envelope.Id);
        Assert.Equal(new MouseMovePayload(1.5, -2), ProtocolJson.GetPayload<MouseMovePayload>(envelope));
    }

    [Fact]
    public async Task Frame_larger_than_limit_is_rejected()
    {
        using var stream = new MemoryStream([0x7F, 0xFF, 0xFF, 0xFF, 1, 2, 3]);
        var ex = await Assert.ThrowsAsync<ProtocolException>(() => FrameCodec.ReadAsync(stream, CancellationToken.None));
        Assert.Equal(ErrorCodes.FrameTooLarge, ex.Code);
    }

    [Fact]
    public async Task Clean_end_of_stream_returns_null()
    {
        using var stream = new MemoryStream();
        Assert.Null(await FrameCodec.ReadAsync(stream, CancellationToken.None));
    }

    [Theory]
    [InlineData("not json", ErrorCodes.Malformed)]
    [InlineData("{\"v\":1,\"id\":1}", ErrorCodes.Malformed)]
    [InlineData("{\"v\":2,\"id\":1,\"t\":\"ping\"}", ErrorCodes.UnsupportedVersion)]
    [InlineData("{\"v\":1,\"id\":-5,\"t\":\"ping\"}", ErrorCodes.Malformed)]
    public void Invalid_envelopes_are_rejected(string json, string expectedCode)
    {
        var ex = Assert.Throws<ProtocolException>(() => ProtocolJson.ParseEnvelope(Encoding.UTF8.GetBytes(json)));
        Assert.Equal(expectedCode, ex.Code);
    }

    [Theory]
    [InlineData("{\"dx\":1e9,\"dy\":0}")]
    [InlineData("{\"dx\":\"a\",\"dy\":0}")]
    [InlineData("[]")]
    public void Invalid_mouse_move_payloads_are_rejected(string payload)
    {
        var envelope = ProtocolJson.ParseEnvelope(Encoding.UTF8.GetBytes($"{{\"v\":1,\"id\":1,\"t\":\"mouse.move\",\"p\":{payload}}}"));
        var ex = Assert.Throws<ProtocolException>(() => ProtocolJson.GetPayload<MouseMovePayload>(envelope));
        Assert.Equal(ErrorCodes.InvalidPayload, ex.Code);
    }

    [Fact]
    public void Key_text_accepts_portuguese_and_rejects_control_characters()
    {
        Assert.Null(new KeyTextPayload("Ação, coração, pão: ç Ç ã õ é ê à ü — 100% ✓").Validate());
        Assert.Null(new KeyTextPayload("linha 1\nlinha\t2").Validate());
        Assert.NotNull(new KeyTextPayload("bell\a").Validate());
        Assert.NotNull(new KeyTextPayload(new string('x', KeyTextPayload.MaxLength + 1)).Validate());
    }

    [Fact]
    public void Key_press_validates_key_and_modifiers()
    {
        Assert.Null(new KeyPressPayload("c", [KeyNames.Ctrl]).Validate());
        Assert.Null(new KeyPressPayload("f4", [KeyNames.Alt]).Validate());
        Assert.NotNull(new KeyPressPayload("rm -rf", null).Validate());
        Assert.NotNull(new KeyPressPayload("c", ["ctrl", "ctrl"]).Validate());
        Assert.NotNull(new KeyPressPayload("c", ["a"]).Validate());
    }

    [Fact]
    public void Proofs_depend_on_key_fingerprint_and_nonces()
    {
        var fp = new byte[32]; var sn = new byte[32]; var cn = new byte[32];
        fp[0] = 1;
        var a = Proofs.Pairing(Proofs.PairingKeyFromCode("123456"), fp, sn, cn);
        Assert.True(Proofs.Matches(a, Proofs.Pairing(Proofs.PairingKeyFromCode("123456"), fp, sn, cn)));
        Assert.False(Proofs.Matches(a, Proofs.Pairing(Proofs.PairingKeyFromCode("123457"), fp, sn, cn)));
        var otherFp = (byte[])fp.Clone(); otherFp[0] = 2;
        Assert.False(Proofs.Matches(a, Proofs.Pairing(Proofs.PairingKeyFromCode("123456"), otherFp, sn, cn)));
        Assert.False(Proofs.Matches(a, Proofs.Auth(Proofs.PairingKeyFromCode("123456"), fp, sn)));
    }
}
