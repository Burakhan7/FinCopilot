using System.Data;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence;
using Hangfire;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinCopilot.Infrastructure.Jobs;

/// <summary>
/// Kullanıcı başına kategorizasyon işinin birleştirilmesi ve karşılıklı dışlama (İP4-4).
/// <list type="bullet">
/// <item><see cref="RequestAsync"/>: satır yoksa <c>queued</c> + Hangfire'a tek iş; <c>queued</c> ise bir şey yapmaz;
/// <c>running</c> ise "tekrar çalıştır" bayrağı. Satır <see cref="StaleAfter"/>'dan eskiyse (iş öldü) devralınır.</item>
/// <item><see cref="RunAsync"/>: kullanıcıya özel <c>sp_getapplock</c> (bekleme yok). Alınamazsa bayrak bırakılıp
/// çıkılır (çalışan iş bir tur daha döner). Tur bitince bayrak yoksa satır silinir, varsa bir tur daha.</item>
/// </list>
/// İş idempotent: tekrar çalışması sonucu değiştirmez.
/// </summary>
public sealed class EnrichmentCoordinator(AppDbContext db, ISyncJobScheduler jobs, TimeProvider clock, ILogger<EnrichmentCoordinator> logger)
    : IEnrichmentRequester
{
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(30);
    /// <summary>Art arda tur sınırı; aşılırsa iş kuyruğa geri konur (sürekli istek gelen kullanıcı diğerlerini bekletmesin).</summary>
    public const int MaxRounds = 5;

    public async Task RequestAsync(Guid userId, CancellationToken ct)
    {
        try
        {
            var now = clock.GetUtcNow();
            var connection = db.Database.GetDbConnection();
            await db.Database.OpenConnectionAsync(ct);
            string? state;
            try
            {
                await using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                MERGE enrichment_runs WITH (HOLDLOCK) AS t
                USING (SELECT @user AS user_id) AS s ON t.user_id = s.user_id
                -- Eski satır (iş öldü) devralınır: queued. Çalışan iş: tekrar bayrağı. Taze queued: değişiklik yok.
                WHEN MATCHED AND (t.updated_at < @stale OR t.state = 'running') THEN UPDATE SET
                    state = CASE WHEN t.updated_at < @stale THEN 'queued' ELSE t.state END,
                    rerun_requested = CASE WHEN t.updated_at < @stale THEN 0 ELSE 1 END,
                    requested_at = CASE WHEN t.updated_at < @stale THEN @now ELSE t.requested_at END,
                    started_at = CASE WHEN t.updated_at < @stale THEN NULL ELSE t.started_at END,
                    updated_at = CASE WHEN t.updated_at < @stale THEN @now ELSE t.updated_at END
                WHEN NOT MATCHED THEN
                    INSERT (user_id, state, rerun_requested, requested_at, updated_at) VALUES (@user, 'queued', 0, @now, @now)
                OUTPUT inserted.state;
                """;
                cmd.Parameters.Add(new SqlParameter("@user", userId));
                cmd.Parameters.Add(new SqlParameter("@now", now));
                cmd.Parameters.Add(new SqlParameter("@stale", now - StaleAfter));
                state = await cmd.ExecuteScalarAsync(ct) as string;
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
            // Yeni satır ya da devralınan eski satır: kuyruğa tek iş. queued/running'de istek birleşti.
            if (state == EnrichmentRun.Queued)
                jobs.EnqueueEnrichment(userId);
        }
        catch (Exception e) when (e is SqlException or InvalidOperationException && !ct.IsCancellationRequested)
        {
            // Senkron bu yüzden başarısız olmaz: bir sonraki senkron yeniden ister.
            logger.LogWarning(e, "Kategorizasyon işi istenemedi: kullanıcı {UserId}", userId);
        }
    }

    /// <summary>İşi çalıştırır; tur sayısını döner (kilit alınamadıysa 0).</summary>
    public async Task<int> RunAsync(Guid userId, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            if (!await TryLockAsync(connection, userId, ct))
            {
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE enrichment_runs SET rerun_requested = 1 WHERE user_id = {userId}", ct);
                logger.LogInformation("Kategorizasyon işi zaten çalışıyor, tekrar istendi: kullanıcı {UserId}", userId);
                return 0;
            }
            try
            {
                for (var round = 1; round <= MaxRounds; round++)
                {
                    var now = clock.GetUtcNow();
                    await db.Database.ExecuteSqlInterpolatedAsync($"""
                        MERGE enrichment_runs WITH (HOLDLOCK) AS t
                        USING (SELECT {userId} AS user_id) AS s ON t.user_id = s.user_id
                        WHEN MATCHED THEN UPDATE SET state = 'running', rerun_requested = 0, started_at = {now}, updated_at = {now}
                        WHEN NOT MATCHED THEN INSERT (user_id, state, rerun_requested, requested_at, started_at, updated_at)
                            VALUES ({userId}, 'running', 0, {now}, {now}, {now});
                        """, ct);
                    await work(ct);
                    var done = await db.Database.ExecuteSqlInterpolatedAsync(
                        $"DELETE FROM enrichment_runs WHERE user_id = {userId} AND rerun_requested = 0", ct);
                    if (done == 1) return round;
                }
                // Sınır aşıldı: kuyruğa geri.
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE enrichment_runs SET state = 'queued', rerun_requested = 0, updated_at = {clock.GetUtcNow()} WHERE user_id = {userId}", ct);
                jobs.EnqueueEnrichment(userId);
                return MaxRounds;
            }
            catch
            {
                // Satır kalırsa sonraki istekler 30 dk kuyruğa eklenmez: sil, sonraki senkron yeniden istesin.
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM enrichment_runs WHERE user_id = {userId}", CancellationToken.None);
                throw;
            }
            finally
            {
                await ReleaseAsync(connection, userId);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static string Resource(Guid userId) => $"enrichment:{userId:N}";

    private static async Task<bool> TryLockAsync(System.Data.Common.DbConnection connection, Guid userId, CancellationToken ct)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "sp_getapplock";
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.Parameters.Add(new SqlParameter("@Resource", Resource(userId)));
        cmd.Parameters.Add(new SqlParameter("@LockMode", "Exclusive"));
        cmd.Parameters.Add(new SqlParameter("@LockOwner", "Session"));
        cmd.Parameters.Add(new SqlParameter("@LockTimeout", SqlDbType.Int) { Value = 0 }); // (string, 0) SqlDbType aşırı yüklemesine gider
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue };
        cmd.Parameters.Add(result);
        await cmd.ExecuteNonQueryAsync(ct);
        return (int)result.Value >= 0;
    }

    private static async Task ReleaseAsync(System.Data.Common.DbConnection connection, Guid userId)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "sp_releaseapplock";
        cmd.CommandType = CommandType.StoredProcedure;
        cmd.Parameters.Add(new SqlParameter("@Resource", Resource(userId)));
        cmd.Parameters.Add(new SqlParameter("@LockOwner", "Session"));
        await cmd.ExecuteNonQueryAsync(CancellationToken.None);
    }
}

/// <summary>
/// Hangfire giriş noktası (Worker). Otomatik yeniden deneme kapalı: ai-service için kendi dayanıklılık politikamız var,
/// model adımı başarısızsa kural sonuçları yazılır ve satırlar sonraki çalıştırmada denenir.
/// </summary>
[AutomaticRetry(Attempts = 0)]
public sealed class EnrichmentJobs(EnrichmentCoordinator coordinator, EnrichmentPipeline pipeline, ILogger<EnrichmentJobs> logger)
{
    [Queue("default")]
    public async Task RunAsync(Guid userId, CancellationToken ct)
    {
        EnrichmentResult? last = null;
        var rounds = await coordinator.RunAsync(userId, async c => last = await pipeline.RunAsync(userId, c), ct);
        if (last is { Categorization: var r })
            logger.LogInformation(
                "Kategorizasyon: kullanıcı {UserId}, {Rounds} tur, {Categorized} kategorilendi, {Remaining} kategorisiz, modele {ModelSent}{ModelError}",
                userId, rounds, r.Categorized, r.Remaining, r.ModelSent, r.ModelError is null ? "" : $" (model hatası: {r.ModelError})");
    }
}
