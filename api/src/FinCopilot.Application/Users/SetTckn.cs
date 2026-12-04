using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Auth;
using FinCopilot.Application.Common;
using FinCopilot.Application.Consents;
using FinCopilot.Domain.Consents;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Application.Users;

/// <summary>
/// TCKN ilk banka bağlamada alınır (ek doğrulama yok). Sonradan değiştirmek için SMS doğrulama bileti
/// (POST /auth/otp/verify) + PIN gerekir ve onaylı (K) banka bağlantısı olmamalıdır: bankadaki rızalar
/// eski numaraya bağlıdır. Yarım kalmış (B/Y) rızalar bankada iptal edilir. Tipik durum: bankada
/// kimlik uyuşmazlığı (iptal kodu 08) sonrası numaranın düzeltilmesi.
/// </summary>
public sealed record SetTcknCommand(Guid UserId, string Tckn, string? Pin = null, string? VerificationToken = null) : IRequest;

public sealed class SetTcknValidator : AbstractValidator<SetTcknCommand>
{
    public SetTcknValidator()
    {
        RuleFor(x => x.Tckn).Must(Tckn.IsValid).WithMessage("Geçerli bir T.C. kimlik numarası girin.");
        RuleFor(x => x.VerificationToken!).ValidVerificationToken().When(x => x.VerificationToken is not null);
    }
}

public sealed class SetTcknHandler(
    IAppDbContext db,
    ISecretProtector protector,
    ITcknHasher hasher,
    OtpService otp,
    PinGuard pins,
    ConsentService consents,
    ILogger<SetTcknHandler> logger) : IRequestHandler<SetTcknCommand>
{
    public async Task Handle(SetTcknCommand request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, ct)
            ?? throw AppProblemException.Unauthorized("user_not_found", "Kullanıcı bulunamadı.");

        var hash = hasher.Hash(request.Tckn);
        var changing = user.TcknEnc is not null;
        List<Consent> pending = [];

        if (changing)
        {
            if (request.Pin is null || request.VerificationToken is null)
                throw AppProblemException.Conflict("tckn_already_set",
                    "Kimlik numarası daha önce kaydedildi. Değiştirmek için SMS kodu ve PIN gerekir.");

            var active = await db.Consents.Where(c => c.UserId == user.Id && RizaDurumu.Aktif.Contains(c.RizaDrm)).ToListAsync(ct);
            if (active.Any(c => c.RizaDrm == RizaDurumu.YetkiKullanildi))
                throw AppProblemException.Conflict("tckn_change_blocked",
                    "Bağlı bankan varken kimlik numarası değiştirilemez. Önce bağlantıları kaldır.");
            pending = active;

            // Bu uç oturumlu: 401 istemcide oturum yenilemeyi tetikler, yanlış PIN için 403 kullanılır.
            switch (await pins.CheckAsync(user, request.Pin, ct))
            {
                case PinCheck.Locked: throw pins.LockedError();
                case PinCheck.Wrong:
                    throw AppProblemException.Forbidden("invalid_pin", $"PIN hatalı. {pins.RemainingAttempts(user)} deneme hakkın kaldı.");
            }
            await otp.RedeemTicketAsync(request.VerificationToken, user.Phone, ct);

            if (user.TcknHash == hash)
            {
                await db.SaveChangesAsync(ct); // bilet harcandı, numara aynı
                return;
            }
        }

        if (await db.Users.AnyAsync(u => u.TcknHash == hash && u.Id != user.Id, ct))
            throw AppProblemException.Conflict("tckn_in_use", "Bu kimlik numarası başka bir hesapta kayıtlı.");

        user.TcknEnc = protector.Protect(request.Tckn, SecretPurpose.Tckn);
        user.TcknHash = hash;
        await db.SaveChangesAsync(ct);

        // Eski numarayla açılmış, onaylanmamış rızalar bankada kapatılır. Başarısız olursa numara yine değişmiştir:
        // bu rızalar eski kimliğe bağlı olduğu için onaylanamaz, rıza bakımı (03:00) takılı B/Y'leri kapatır.
        foreach (var consent in pending)
        {
            try
            {
                await consents.RevokeAsync(consent, ct);
            }
            catch (HhsException e)
            {
                logger.LogWarning(e, "TCKN değişikliği: bekleyen rıza {ConsentId} bankada iptal edilemedi", consent.Id);
            }
        }
    }
}
