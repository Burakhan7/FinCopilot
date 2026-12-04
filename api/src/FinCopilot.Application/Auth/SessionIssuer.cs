using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Auth;

public sealed record AuthTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public sealed class SessionIssuer(IAppDbContext db, ITokenService tokens, TimeProvider clock)
{
    /// <summary>Cihazdaki eski oturumları kapatır, yenisini ekler (kaydetmek çağıranın işi).</summary>
    public async Task<AuthTokens> IssueAsync(Guid userId, Guid userDeviceId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();

        var previous = await db.UserSessions
            .Where(s => s.UserDeviceId == userDeviceId && s.RevokedAt == null)
            .ToListAsync(ct);
        // Bu istekte zaten kapatılmış olanların (ör. PIN sıfırlama) nedeni korunur.
        foreach (var s in previous.Where(s => s.RevokedAt is null))
            Revoke(s, now, "relogin");

        var refreshToken = tokens.CreateRefreshToken();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            UserDeviceId = userDeviceId,
            RefreshTokenHash = SecretHash.Sha256(refreshToken),
            CreatedAt = now,
            ExpiresAt = now + tokens.RefreshTokenLifetime,
        };
        db.UserSessions.Add(session);

        var access = tokens.CreateAccessToken(userId, session.Id);
        return new AuthTokens(access.Token, access.ExpiresAt, refreshToken, session.ExpiresAt);
    }

    /// <summary>
    /// Refresh token'ın geçerli oturumunu bulur. Döndürülmüş eski bir token tekrar geldiyse token çalınmış
    /// olabilir: o oturum kapatılır (kaydedilir). Geçersizse 401 invalid_refresh_token.
    /// </summary>
    public async Task<UserSession> ResolveAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = SecretHash.Sha256(refreshToken);

        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);
        if (session is null)
        {
            var reused = await db.UserSessions.FirstOrDefaultAsync(s => s.PreviousRefreshTokenHash == hash && s.RevokedAt == null, ct);
            if (reused is not null)
            {
                Revoke(reused, now, "reuse_detected");
                await db.SaveChangesAsync(ct);
            }
            throw InvalidRefreshToken();
        }

        if (session.RevokedAt is not null || session.ExpiresAt <= now)
            throw InvalidRefreshToken();
        return session;
    }

    /// <summary>Kullanıcının bütün açık oturumlarını kapatır (kaydetmek çağıranın işi).</summary>
    public async Task RevokeAllAsync(Guid userId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var open = await db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null).ToListAsync(ct);
        foreach (var s in open)
            Revoke(s, now, reason);
    }

    public static AppProblemException InvalidRefreshToken() =>
        AppProblemException.Unauthorized("invalid_refresh_token", "Oturumun süresi doldu. Tekrar giriş yapın.");

    public AuthTokens Rotate(UserSession session)
    {
        var now = clock.GetUtcNow();
        var refreshToken = tokens.CreateRefreshToken();

        session.PreviousRefreshTokenHash = session.RefreshTokenHash;
        session.RefreshTokenHash = SecretHash.Sha256(refreshToken);
        session.LastUsedAt = now;
        session.ExpiresAt = now + tokens.RefreshTokenLifetime;

        var access = tokens.CreateAccessToken(session.UserId, session.Id);
        return new AuthTokens(access.Token, access.ExpiresAt, refreshToken, session.ExpiresAt);
    }

    public static void Revoke(UserSession session, DateTimeOffset now, string reason)
    {
        session.RevokedAt = now;
        session.RevokeReason = reason;
    }
}
