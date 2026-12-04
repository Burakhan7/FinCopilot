using FinCopilot.Application.Abstractions;
using FluentValidation;
using MediatR;

namespace FinCopilot.Application.Auth;

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthTokens>;

public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
}

public sealed class RefreshTokenHandler(IAppDbContext db, SessionIssuer sessions)
    : IRequestHandler<RefreshTokenCommand, AuthTokens>
{
    public async Task<AuthTokens> Handle(RefreshTokenCommand request, CancellationToken ct)
    {
        var session = await sessions.ResolveAsync(request.RefreshToken, ct);
        var tokens = sessions.Rotate(session);
        await db.SaveChangesAsync(ct);
        return tokens;
    }
}
