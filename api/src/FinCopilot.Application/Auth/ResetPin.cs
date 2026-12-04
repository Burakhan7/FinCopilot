using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Identity;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Auth;

/// <summary>
/// "PIN'imi unuttum": SMS doğrulama bileti + yeni PIN. Kilit kalkar, bütün cihazlardaki oturumlar kapanır
/// (pin_reset), bu cihazda yeni oturum açılır (cihaz yoksa SMS kanıtıyla kaydedilir).
/// </summary>
public sealed record ResetPinCommand(
    string Phone,
    string VerificationToken,
    string NewPin,
    string DeviceId,
    string Platform) : IRequest<AuthTokens>;

public sealed class ResetPinValidator : AbstractValidator<ResetPinCommand>
{
    public ResetPinValidator()
    {
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.VerificationToken).ValidVerificationToken();
        RuleFor(x => x.NewPin).ValidPin();
        RuleFor(x => x.DeviceId).ValidDeviceId();
        RuleFor(x => x.Platform).ValidPlatform();
    }
}

public sealed class ResetPinHandler(
    IAppDbContext db,
    OtpService otp,
    SessionIssuer sessions,
    PinGuard pins,
    TimeProvider clock) : IRequestHandler<ResetPinCommand, AuthTokens>
{
    public async Task<AuthTokens> Handle(ResetPinCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var phone = PhoneNumber.Normalize(request.Phone);

        await otp.RedeemTicketAsync(request.VerificationToken, phone, ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Phone == phone, ct)
            ?? throw AppProblemException.NotFound("user_not_found", "Bu numarayla kayıtlı hesap yok.");

        pins.SetPin(user, request.NewPin);
        await sessions.RevokeAllAsync(user.Id, "pin_reset", ct);

        var device = await db.UserDevices.FirstOrDefaultAsync(d => d.UserId == user.Id && d.DeviceId == request.DeviceId, ct);
        if (device is null)
        {
            device = new UserDevice { Id = Guid.NewGuid(), UserId = user.Id, DeviceId = request.DeviceId, Platform = request.Platform };
            db.UserDevices.Add(device);
        }
        device.Platform = request.Platform;
        device.LastSeenAt = now;

        var tokens = await sessions.IssueAsync(user.Id, device.Id, ct);
        await db.SaveChangesAsync(ct);
        return tokens;
    }
}
