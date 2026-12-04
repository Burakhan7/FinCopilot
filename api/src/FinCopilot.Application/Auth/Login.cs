using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Identity;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Auth;

/// <summary>
/// Kayıtlı cihazda telefon + PIN yeterli. Yeni cihazda ayrıca SMS doğrulaması gerekir: tercihen
/// <see cref="VerificationToken"/> (POST /auth/otp/verify), eski istemciler için ChallengeId + Code.
/// Hiçbiri yoksa 403 device_verification_required döner ve istemci önce /auth/otp çağırır.
/// </summary>
public sealed record LoginCommand(
    string Phone,
    string Pin,
    string DeviceId,
    string Platform,
    Guid? ChallengeId = null,
    string? Code = null,
    string? VerificationToken = null) : IRequest<AuthTokens>;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Pin).NotEmpty();
        RuleFor(x => x.DeviceId).ValidDeviceId();
        RuleFor(x => x.Platform).ValidPlatform();
        RuleFor(x => x.VerificationToken!).ValidVerificationToken().When(x => x.VerificationToken is not null);
        When(x => x.ChallengeId is not null || x.Code is not null, () =>
        {
            RuleFor(x => x.ChallengeId).NotEmpty();
            RuleFor(x => x.Code!).ValidOtpCode();
        });
    }
}

public sealed class LoginHandler(
    IAppDbContext db,
    OtpService otp,
    SessionIssuer sessions,
    PinGuard pins,
    TimeProvider clock) : IRequestHandler<LoginCommand, AuthTokens>
{
    public async Task<AuthTokens> Handle(LoginCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var phone = PhoneNumber.Normalize(request.Phone);

        // Numaranın kayıtlı olup olmadığını sızdırmamak için tek tip hata.
        var user = await db.Users.FirstOrDefaultAsync(u => u.Phone == phone, ct)
            ?? throw InvalidCredentials();

        switch (await pins.CheckAsync(user, request.Pin, ct))
        {
            case PinCheck.Locked: throw pins.LockedError();
            case PinCheck.Wrong: throw InvalidCredentials();
        }

        var device = await db.UserDevices.FirstOrDefaultAsync(d => d.UserId == user.Id && d.DeviceId == request.DeviceId, ct);
        if (device is null)
        {
            if (!await otp.ProvePhoneAsync(phone, request.VerificationToken, request.ChallengeId, request.Code, ct))
                throw AppProblemException.Forbidden("device_verification_required", "Yeni cihaz: SMS ile doğrulama gerekli.");

            device = new UserDevice { Id = Guid.NewGuid(), UserId = user.Id, DeviceId = request.DeviceId, Platform = request.Platform };
            db.UserDevices.Add(device);
        }
        device.Platform = request.Platform;
        device.LastSeenAt = now;

        var tokens = await sessions.IssueAsync(user.Id, device.Id, ct);
        await db.SaveChangesAsync(ct);
        return tokens;
    }

    private static AppProblemException InvalidCredentials() =>
        AppProblemException.Unauthorized("invalid_credentials", "Telefon numarası veya PIN hatalı.");
}
