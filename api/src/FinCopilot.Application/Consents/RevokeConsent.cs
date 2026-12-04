using FinCopilot.Application.Common;
using MediatR;

namespace FinCopilot.Application.Consents;

/// <summary>Kullanıcı bağlantıyı uygulamadan kaldırır (ÖHVPS iptal kodu 03).</summary>
public sealed record RevokeConsentCommand(Guid UserId, Guid ConsentId) : IRequest;

public sealed class RevokeConsentHandler(ConsentService consents)
    : IRequestHandler<RevokeConsentCommand>
{
    public async Task Handle(RevokeConsentCommand request, CancellationToken ct)
    {
        var consent = await consents.GetOwnedAsync(request.UserId, request.ConsentId, ct);
        if (!consent.IsActive)
            throw AppProblemException.Conflict("consent_not_active", "Bu bağlantı zaten kapalı.");

        await consents.RevokeAsync(consent, ct);
    }
}
