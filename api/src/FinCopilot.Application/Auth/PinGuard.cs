using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Identity;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Auth;

public enum PinCheck
{
    Ok,
    Wrong,
    /// <summary>Hesap kilitli (önceden ya da bu hatalı denemeyle kilitlendi).</summary>
    Locked,
}

/// <summary>
/// PIN doğrulama ve hatalı deneme kilidi; giriş (/auth/login) ve kilit açma (/auth/unlock) aynı sayacı paylaşır.
/// <see cref="AuthOptions.MaxPinAttempts"/> hatalı denemede hesap <see cref="AuthOptions.PinLockoutDuration"/> kilitlenir.
/// </summary>
public sealed class PinGuard(IAppDbContext db, IPinHasher pinHasher, TimeProvider clock, IOptions<AuthOptions> options)
{
    private readonly AuthOptions _o = options.Value;

    /// <summary>Başarıda sayaç sıfırlanır (kaydetmek çağıranın işi); hatalı denemede sayaç hemen kaydedilir.</summary>
    public async Task<PinCheck> CheckAsync(User user, string pin, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (user.LockedUntil > now)
            return PinCheck.Locked;

        var result = user.PinHash is null ? PinVerification.Failed : pinHasher.Verify(user.PinHash, pin);
        if (result == PinVerification.Failed)
        {
            user.FailedPinAttempts++;
            var lockedNow = user.FailedPinAttempts >= _o.MaxPinAttempts;
            if (lockedNow)
            {
                user.LockedUntil = now + _o.PinLockoutDuration;
                user.FailedPinAttempts = 0;
            }
            await db.SaveChangesAsync(ct);
            return lockedNow ? PinCheck.Locked : PinCheck.Wrong;
        }

        if (result == PinVerification.SuccessRehashNeeded)
            user.PinHash = pinHasher.Hash(pin);
        user.FailedPinAttempts = 0;
        user.LockedUntil = null;
        return PinCheck.Ok;
    }

    /// <summary>Yeni PIN: sayaç ve kilit sıfırlanır.</summary>
    public void SetPin(User user, string pin)
    {
        user.PinHash = pinHasher.Hash(pin);
        user.FailedPinAttempts = 0;
        user.LockedUntil = null;
    }

    public int RemainingAttempts(User user) => _o.MaxPinAttempts - user.FailedPinAttempts;

    public AppProblemException LockedError() =>
        AppProblemException.Locked("account_locked",
            $"Çok fazla hatalı PIN. {_o.PinLockoutDuration.TotalMinutes:0} dakika sonra tekrar deneyin ya da PIN'inizi SMS ile sıfırlayın.");
}
