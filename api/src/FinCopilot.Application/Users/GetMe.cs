using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Users;

public sealed record GetMeQuery(Guid UserId) : IRequest<MeDto>;

/// <param name="TcknMasked">Kullanıcının girdiği numarayı tanıması için: ilk 3 ve son 2 hane (örn. 100******14).</param>
public sealed record MeDto(Guid Id, string Phone, string? FullName, bool HasTckn, string? TcknMasked, DateTimeOffset CreatedAt);

public sealed class GetMeHandler(IAppDbContext db, ISecretProtector protector) : IRequestHandler<GetMeQuery, MeDto>
{
    public async Task<MeDto> Handle(GetMeQuery request, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.UserId, ct)
            ?? throw AppProblemException.Unauthorized("user_not_found", "Kullanıcı bulunamadı.");
        var masked = u.TcknEnc is null ? null : Tckn.Mask(protector.Unprotect(u.TcknEnc, SecretPurpose.Tckn));
        return new MeDto(u.Id, u.Phone, u.FullName, u.TcknEnc != null, masked, u.CreatedAt);
    }
}
