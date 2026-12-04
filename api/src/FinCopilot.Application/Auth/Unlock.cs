using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Auth;

/// <summary>
/// Uygulama açılışında PIN kilidi: cihazdaki oturum (refresh token) + PIN ile açılır, yeni oturum açılmaz,
/// mevcut oturum döndürülür. Hatalı PIN sayacı girişle ortaktır (<see cref="PinGuard"/>).
/// </summary>
public sealed record UnlockCommand(string RefreshToken, string Pin, string DeviceId) : IRequest<AuthTokens>;

public sealed class UnlockValidator : AbstractValidator<UnlockCommand>
{
    public UnlockValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Pin).NotEmpty();
        RuleFor(x => x.DeviceId).ValidDeviceId();
    }
}

public sealed class UnlockHandler(IAppDbContext db, SessionIssuer sessions, PinGuard pins, TimeProvider clock)
    : IRequestHandler<UnlockCommand, AuthTokens>
{
    public async Task<AuthTokens> Handle(UnlockCommand request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var session = await sessions.ResolveAsync(request.RefreshToken, ct);
        var device = await db.UserDevices.FirstAsync(d => d.Id == session.UserDeviceId, ct);

        // Token başka bir cihazdan geldi: kopyalanmış olabilir, oturumu kapat.
        if (device.DeviceId != request.DeviceId)
        {
            SessionIssuer.Revoke(session, now, "device_mismatch");
            await db.SaveChangesAsync(ct);
            throw SessionIssuer.InvalidRefreshToken();
        }

        var user = await db.Users.FirstAsync(u => u.Id == session.UserId, ct);
        switch (await pins.CheckAsync(user, request.Pin, ct))
        {
            case PinCheck.Locked: throw pins.LockedError();
            case PinCheck.Wrong:
                var left = pins.RemainingAttempts(user);
                throw AppProblemException.Unauthorized("invalid_pin", $"PIN hatalı. {left} deneme hakkın kaldı.");
        }

        device.LastSeenAt = now;
        var tokens = sessions.Rotate(session);
        await db.SaveChangesAsync(ct);
        return tokens;
    }
}
