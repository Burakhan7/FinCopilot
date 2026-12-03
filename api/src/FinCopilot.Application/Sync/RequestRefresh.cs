using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.Consents;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Sync;

/// <summary>
/// Kullanıcı yenilemesi (uygulama açılışı / aşağı çekme): bağlı her banka için kullanıcı tetikli senkron kuyruğa atılır.
/// ÖHVPS'te PSU-Initiated=E sadece kullanıcı etkileşimdeyken kullanılabildiği için bu tetik istemciden gelir.
/// </summary>
public sealed record RequestRefreshCommand(Guid UserId) : IRequest<RefreshRequestDto>;

/// <param name="Queued">Yenilemesi kuyruğa atılan rızalar; ilerleme GET /consents/{id} → lastSync ile izlenir.</param>
/// <param name="Skipped">Son <see cref="RequestRefreshHandler.Cooldown"/> içinde zaten yenilenmiş olanlar.</param>
public sealed record RefreshRequestDto(IReadOnlyList<Guid> Queued, IReadOnlyList<Guid> Skipped);

public sealed class RequestRefreshHandler(IAppDbContext db, ISyncJobScheduler jobs, TimeProvider clock)
    : IRequestHandler<RequestRefreshCommand, RefreshRequestDto>
{
    /// <summary>Aynı banka için iki kullanıcı yenilemesi arasında en az bu kadar süre (bankayı gereksiz sorgulamamak için).</summary>
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    public async Task<RefreshRequestDto> Handle(RequestRefreshCommand request, CancellationToken ct)
    {
        var since = clock.GetUtcNow() - Cooldown;
        var consents = await db.Consents.AsNoTracking()
            .Where(c => c.UserId == request.UserId && c.RizaDrm == RizaDurumu.YetkiKullanildi && c.Token != null)
            .Select(c => new
            {
                c.Id,
                Recent = db.SyncJobs.Any(j => j.ConsentId == c.Id && j.Resource == SyncKind.UserRefresh
                                              && j.StartedAt >= since && j.Status != SyncStatus.Failed),
            })
            .ToListAsync(ct);

        foreach (var c in consents.Where(c => !c.Recent))
            jobs.EnqueueUserRefresh(c.Id);

        return new RefreshRequestDto(
            consents.Where(c => !c.Recent).Select(c => c.Id).ToList(),
            consents.Where(c => c.Recent).Select(c => c.Id).ToList());
    }
}
