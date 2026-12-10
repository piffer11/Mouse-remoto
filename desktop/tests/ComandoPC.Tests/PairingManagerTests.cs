using ComandoPC.Protocol;
using ComandoPC.Server;

namespace ComandoPC.Tests;

public class PairingManagerTests
{
    private static readonly byte[] Fingerprint = Enumerable.Repeat((byte)7, 32).ToArray();
    private static readonly byte[] ServerNonce = Enumerable.Repeat((byte)1, 32).ToArray();
    private static readonly byte[] ClientNonce = Enumerable.Repeat((byte)2, 32).ToArray();

    private static (PairingManager Manager, ManualTimeProvider Time) Create()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        return (new PairingManager(new ServerOptions(), time), time);
    }

    private static byte[] ProofFor(string code) =>
        Proofs.Pairing(Proofs.PairingKeyFromCode(code), Fingerprint, ServerNonce, ClientNonce);

    private static PairingVerification Verify(PairingManager manager, string code) =>
        manager.Verify(PairingMethods.Code, ProofFor(code), Fingerprint, ServerNonce, ClientNonce);

    private static string WrongCode(string code) => code == "000000" ? "000001" : "000000";

    [Fact]
    public void Generated_code_has_six_digits_and_is_single_use()
    {
        var (manager, _) = Create();
        var info = manager.EnsureActiveCode()!;

        Assert.Matches("^[0-9]{6}$", info.Code);
        Assert.Equal(PairingOutcome.Success, Verify(manager, info.Code).Outcome);
        Assert.Equal(PairingOutcome.NoActiveCode, Verify(manager, info.Code).Outcome);
    }

    [Fact]
    public void Code_expires_after_lifetime()
    {
        var (manager, time) = Create();
        var info = manager.EnsureActiveCode()!;
        time.Advance(TimeSpan.FromSeconds(121));

        Assert.Null(manager.Current);
        Assert.Equal(PairingOutcome.Expired, Verify(manager, info.Code).Outcome);
    }

    [Fact]
    public void Attempts_are_limited_then_cooldown_applies()
    {
        var (manager, time) = Create();
        var info = manager.EnsureActiveCode()!;
        var wrong = WrongCode(info.Code);

        for (var i = 0; i < 4; i++) Assert.Equal(PairingOutcome.Invalid, Verify(manager, wrong).Outcome);
        var last = Verify(manager, wrong);
        Assert.Equal(PairingOutcome.TooManyAttempts, last.Outcome);
        Assert.True(last.RetryAfterSeconds > 0);

        // Nem o código correto vale mais, e não se gera outro durante a espera.
        Assert.Equal(PairingOutcome.CoolingDown, Verify(manager, info.Code).Outcome);
        Assert.Null(manager.GenerateNewCode());

        time.Advance(TimeSpan.FromSeconds(31));
        Assert.NotNull(manager.GenerateNewCode());
    }

    [Fact]
    public void Regenerating_invalidates_previous_code()
    {
        var (manager, _) = Create();
        var first = manager.EnsureActiveCode()!;
        var second = manager.GenerateNewCode()!;
        if (first.Code == second.Code) return; // coincidência de 1 em 10^6

        Assert.Equal(PairingOutcome.Invalid, Verify(manager, first.Code).Outcome);
        Assert.Equal(PairingOutcome.Success, Verify(manager, second.Code).Outcome);
    }

    [Fact]
    public void Qr_secret_pairs_with_qr_method_only()
    {
        var (manager, _) = Create();
        var info = manager.EnsureActiveCode()!;
        var qrProof = Proofs.Pairing(info.QrSecret, Fingerprint, ServerNonce, ClientNonce);

        Assert.Equal(PairingOutcome.Invalid, manager.Verify(PairingMethods.Code, qrProof, Fingerprint, ServerNonce, ClientNonce).Outcome);
        Assert.Equal(PairingOutcome.Success, manager.Verify(PairingMethods.Qr, qrProof, Fingerprint, ServerNonce, ClientNonce).Outcome);
    }
}
