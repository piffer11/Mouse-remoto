using System.Net;
using System.Security.Cryptography;
using ComandoPC.Protocol;

namespace ComandoPC.Server;

/// <summary>Código ativo: 6 dígitos para digitar e um segredo de 128 bits para o QR Code.</summary>
public sealed record PairingCodeInfo(string Code, byte[] QrSecret, DateTimeOffset ExpiresAt, int AttemptsLeft);

public enum PairingOutcome { Success, NoActiveCode, Invalid, Expired, TooManyAttempts, CoolingDown }

public readonly record struct PairingVerification(PairingOutcome Outcome, int RetryAfterSeconds = 0);

/// <summary>
/// Gera e valida códigos de pareamento: uso único, validade limitada, limite de tentativas
/// e espera obrigatória após esgotá-las.
/// </summary>
public sealed class PairingManager(ServerOptions options, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private PairingCodeInfo? _current;
    private DateTimeOffset _cooldownUntil;

    /// <summary>O código mudou (gerado, consumido, expirado ou tentativa gasta).</summary>
    public event Action? Changed;

    /// <summary>Um celular pediu para parear: a interface deve exibir o código.</summary>
    public event Action<IPAddress>? PairingRequested;

    public PairingCodeInfo? Current
    {
        get
        {
            lock (_gate) return IsValid(_current) ? _current : null;
        }
    }

    public TimeSpan CooldownRemaining
    {
        get
        {
            var remaining = _cooldownUntil - _time.GetUtcNow();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    /// <summary>Retorna o código válido atual ou gera um novo. Null durante a espera após muitas tentativas.</summary>
    public PairingCodeInfo? EnsureActiveCode()
    {
        lock (_gate)
        {
            if (IsValid(_current)) return _current;
        }
        return GenerateNewCode();
    }

    /// <summary>Descarta o código atual e gera outro ("Gerar novo código"). Null durante a espera.</summary>
    public PairingCodeInfo? GenerateNewCode()
    {
        PairingCodeInfo? created = null;
        lock (_gate)
        {
            if (CooldownRemaining > TimeSpan.Zero) return null;
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            created = _current = new PairingCodeInfo(code, RandomNumberGenerator.GetBytes(ProtocolConstants.QrSecretBytes),
                _time.GetUtcNow() + options.PairingCodeLifetime, options.MaxPairingAttempts);
        }
        Changed?.Invoke();
        return created;
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            if (_current is null) return;
            _current = null;
        }
        Changed?.Invoke();
    }

    /// <summary>Confere a prova enviada pelo celular. Sucesso consome o código; erro gasta uma tentativa.</summary>
    public PairingVerification Verify(string method, ReadOnlySpan<byte> proof, ReadOnlySpan<byte> fingerprint,
        ReadOnlySpan<byte> serverNonce, ReadOnlySpan<byte> clientNonce)
    {
        PairingVerification result;
        lock (_gate)
        {
            result = VerifyLocked(method, proof, fingerprint, serverNonce, clientNonce);
        }
        Changed?.Invoke();
        return result;
    }

    private PairingVerification VerifyLocked(string method, ReadOnlySpan<byte> proof, ReadOnlySpan<byte> fingerprint,
        ReadOnlySpan<byte> serverNonce, ReadOnlySpan<byte> clientNonce)
    {
        var cooldown = CooldownRemaining;
        if (cooldown > TimeSpan.Zero)
            return new(PairingOutcome.CoolingDown, (int)Math.Ceiling(cooldown.TotalSeconds));
        if (_current is null)
            return new(PairingOutcome.NoActiveCode);
        if (_time.GetUtcNow() >= _current.ExpiresAt)
        {
            _current = null;
            return new(PairingOutcome.Expired);
        }

        var key = method == PairingMethods.Qr ? _current.QrSecret : Proofs.PairingKeyFromCode(_current.Code);
        var expected = Proofs.Pairing(key, fingerprint, serverNonce, clientNonce);
        if (Proofs.Matches(expected, proof))
        {
            _current = null; // uso único
            return new(PairingOutcome.Success);
        }

        var attemptsLeft = _current.AttemptsLeft - 1;
        if (attemptsLeft > 0)
        {
            _current = _current with { AttemptsLeft = attemptsLeft };
            return new(PairingOutcome.Invalid);
        }

        _current = null;
        _cooldownUntil = _time.GetUtcNow() + options.PairingCooldown;
        return new(PairingOutcome.TooManyAttempts, (int)Math.Ceiling(options.PairingCooldown.TotalSeconds));
    }

    internal void NotifyPairingRequested(IPAddress address) => PairingRequested?.Invoke(address);

    private bool IsValid(PairingCodeInfo? info) => info is not null && _time.GetUtcNow() < info.ExpiresAt;
}
