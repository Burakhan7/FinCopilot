using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Alerts;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Infrastructure.Jobs;

/// <summary>
/// Her gün 08:00 TR uyarı değerlendirmesi (İP5-7): yalnız DB'deki veriyle, HHS sorgusu yok (kota harcamaz). Kullanıcı başına
/// ayrı kapsam; bir kullanıcının hatası diğerlerini durdurmaz.
/// </summary>
[AutomaticRetry(Attempts = 0)]
public sealed class AlertJobs(IAppDbContext db, IServiceScopeFactory scopes, ILogger<AlertJobs> logger)
{
    public const string DailyId = "alerts-daily";
    public const string DailyCron = "0 8 * * *";

    public async Task<int> DailyAsync(CancellationToken ct)
    {
        var users = await db.Accounts.AsNoTracking().Where(a => a.IsActive).Select(a => a.UserId)
            .Union(db.Cards.AsNoTracking().Where(c => c.IsActive).Select(c => c.UserId)).ToListAsync(ct);
        var changed = 0;
        foreach (var userId in users)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var r = await scope.ServiceProvider.GetRequiredService<AlertEvaluator>().RunAsync(userId, ct);
                changed += r.Created.Count + r.Escalated.Count + r.Resolved.Count;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Uyarı değerlendirmesi başarısız: {UserId}", userId);
            }
        }
        return changed;
    }
}
