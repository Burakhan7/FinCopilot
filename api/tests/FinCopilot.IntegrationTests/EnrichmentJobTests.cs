using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Infrastructure.Jobs;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>İP4-4: senkron sonrası kategorizasyon işi (birleştirme, kilit, model adımı, ai-service kapalıyken).</summary>
[Collection(ApiCollection.Name)]
public class EnrichmentJobTests(ApiFactory factory) : IDisposable
{
    private static readonly DateTimeOffset T = new(2026, 11, 16, 10, 0, 0, TimeSpan.FromHours(3));

    public void Dispose() => factory.Ai.Reset();

    private sealed record Seeded(Guid UserId, Guid Account, Guid Card);

    private async Task<Seeded> SeedAsync()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = ApiFactory.TestBankCode, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        var account = new Account { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = "H1", ParaBirimi = "TRY", HspShb = "AYSE DEMIR" };
        var card = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };
        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, account, card);
        await db.SaveChangesAsync();
        return new(user.Id, account.Id, card.Id);
    }

    private static CardTransaction Card(Guid card, string merchant, int installments = 1) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = Guid.NewGuid().ToString("N")[..12], Amount = 250m, Currency = "TRY",
        Direction = "B", DescriptionRaw = merchant, OccurredAt = T, InstallmentCount = installments,
    };

    private async Task AddAsync(params object[] rows)
    {
        await using var db = factory.CreateDbContext();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private async Task<int> RunCoordinatedAsync(Guid userId, Func<CancellationToken, Task> work)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<EnrichmentCoordinator>().RunAsync(userId, work, CancellationToken.None);
    }

    private async Task RequestAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IEnrichmentRequester>().RequestAsync(userId, CancellationToken.None);
    }

    private int Enqueued(Guid userId) => factory.Jobs.Enrichments.Count(u => u == userId);

    [Fact]
    public async Task Three_syncs_in_a_row_run_the_job_at_most_twice()
    {
        var u = await SeedAsync();

        // Kuyrukta iş varken gelen istekler eklenmez.
        await RequestAsync(u.UserId);
        await RequestAsync(u.UserId);
        await RequestAsync(u.UserId);
        Assert.Equal(1, Enqueued(u.UserId));

        // İş çalışırken iki senkron daha biter: bir tur daha döner, yeni iş kuyruğa girmez.
        var runs = 0;
        var rounds = await RunCoordinatedAsync(u.UserId, async _ =>
        {
            if (++runs == 1)
            {
                await RequestAsync(u.UserId);
                await RequestAsync(u.UserId);
            }
        });
        Assert.Equal((2, 2), (rounds, runs));
        Assert.Equal(1, Enqueued(u.UserId));

        await using (var db = factory.CreateDbContext())
            Assert.False(await db.EnrichmentRuns.AnyAsync(r => r.UserId == u.UserId)); // iş bitti, satır yok
        await RequestAsync(u.UserId);
        Assert.Equal(2, Enqueued(u.UserId)); // sonraki senkron yeni iş ekler
    }

    [Fact]
    public async Task Job_without_the_lock_leaves_the_flag_and_exits_without_error()
    {
        var u = await SeedAsync();
        await RequestAsync(u.UserId);

        // Başka bir çalışan kilidi tutuyor.
        await using var other = new SqlConnection(factory.ConnectionString);
        await other.OpenAsync();
        await using (var cmd = new SqlCommand("EXEC sp_getapplock @Resource = @r, @LockMode = 'Exclusive', @LockOwner = 'Session'", other))
        {
            cmd.Parameters.AddWithValue("@r", $"enrichment:{u.UserId:N}");
            await cmd.ExecuteNonQueryAsync();
        }
        var ran = false;
        Assert.Equal(0, await RunCoordinatedAsync(u.UserId, _ => { ran = true; return Task.CompletedTask; }));
        Assert.False(ran);
        await using var db = factory.CreateDbContext();
        Assert.True((await db.EnrichmentRuns.SingleAsync(r => r.UserId == u.UserId)).RerunRequested);
    }

    [Fact]
    public async Task Failing_work_clears_the_row_so_the_next_sync_can_request_again()
    {
        var u = await SeedAsync();
        await RequestAsync(u.UserId);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RunCoordinatedAsync(u.UserId, _ => throw new InvalidOperationException("db")));
        await RequestAsync(u.UserId);
        Assert.Equal(2, Enqueued(u.UserId));
    }

    [Fact]
    public async Task Sync_requests_the_job()
    {
        var before = factory.Jobs.Enrichments.Count;
        using var scope = factory.Services.CreateScope();
        var u = await SeedAsync();
        await scope.ServiceProvider.GetRequiredService<IEnrichmentRequester>().RequestAsync(u.UserId, CancellationToken.None);
        Assert.Equal(before + 1, factory.Jobs.Enrichments.Count);
    }

    [Fact]
    public async Task Model_categorizes_only_what_rules_left_and_job_is_idempotent()
    {
        var u = await SeedAsync();
        var listed = Card(u.Card, "MIGROS 4521 KADIKOY TR");          // liste: model gerekmez
        var unknown = Card(u.Card, "ZQX KIRTASIYE EVI");             // kurallar karar veremez → model
        var installment = Card(u.Card, "ZQX ELEKTRONIK", installments: 6);
        var lowModel = Card(u.Card, "ZQX BELIRSIZ");                  // model 0,60 × 0,8 = 0,48 < baraj
        await AddAsync(listed, unknown, installment, lowModel);
        factory.Ai.ByDescription["ZQX KIRTASIYE EVI"] = ("egitim", 0.90m);
        factory.Ai.ByDescription["ZQX ELEKTRONIK"] = ("elektronik", 0.95m);
        factory.Ai.ByDescription["ZQX BELIRSIZ"] = ("diger", 0.60m);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EnrichmentJobs>().RunAsync(u.UserId, CancellationToken.None);

        var sent = factory.Ai.Received.ToList();
        Assert.Equal(["ZQX BELIRSIZ", "ZQX ELEKTRONIK", "ZQX KIRTASIYE EVI"], sent.Select(i => i.Description).Order());
        Assert.All(sent, i => Assert.Equal(("card", null, "B"), (i.Kind, i.IslTur, i.Direction))); // kartta islTur yok
        Assert.Equal(6, sent.Single(i => i.Description == "ZQX ELEKTRONIK").InstallmentCount);

        async Task<CardTransaction> Get(Guid id)
        {
            await using var db = factory.CreateDbContext();
            return await db.CardTransactions.AsNoTracking().SingleAsync(t => t.Id == id);
        }
        var m = await Get(unknown.Id);
        Assert.Equal((CategoryCatalog.IdOf("egitim"), CategorySource.Fusion, 0.72m, FakeAiCategorizer.Version, "model 0,90"),
            (m.CategoryId, m.CategorySource, m.CategoryConfidence, m.CategoryModelVersion, m.CategoryReason));
        Assert.Null((await Get(listed.Id)).CategoryModelVersion);
        var low = await Get(lowModel.Id);
        Assert.Null(low.CategoryId);
        Assert.StartsWith("baraj altı: en iyi aday diger 0,48", low.CategoryReason);

        // İkinci çalıştırma sonucu değiştirmez; yalnız kategorisiz kalan modele yeniden gider.
        factory.Ai.Received.Clear();
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EnrichmentJobs>().RunAsync(u.UserId, CancellationToken.None);
        Assert.Equal(["ZQX BELIRSIZ"], factory.Ai.Received.Select(i => i.Description));
        Assert.Equal((m.CategoryId, m.CategoryConfidence), ((await Get(unknown.Id)).CategoryId, (await Get(unknown.Id)).CategoryConfidence));
    }

    [Fact]
    public async Task With_ai_service_down_the_job_succeeds_and_rule_results_are_written()
    {
        var u = await SeedAsync();
        var listed = Card(u.Card, "MIGROS 4521 KADIKOY TR");
        var unknown = Card(u.Card, "ZQX KIRTASIYE EVI");
        var salary = new Transaction
        {
            Id = Guid.NewGuid(), AccountId = u.Account, IslNo = "S1", Amount = 50_000m, Currency = "TRY", Direction = "A",
            IslTur = "EFT", IslAmc = "05", DescriptionRaw = "MAAS", CounterpartyName = "ZQX AS", OccurredAt = T,
        };
        await AddAsync(listed, unknown, salary);
        factory.Ai.Down = true;

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<EnrichmentJobs>().RunAsync(u.UserId, CancellationToken.None);

        await using var db = factory.CreateDbContext();
        Assert.Equal(CategoryCatalog.IdOf("market"), (await db.CardTransactions.SingleAsync(t => t.Id == listed.Id)).CategoryId);
        Assert.Equal(CategoryCatalog.IdOf("maas"), (await db.Transactions.SingleAsync(t => t.Id == salary.Id)).CategoryId);
        Assert.Null((await db.CardTransactions.SingleAsync(t => t.Id == unknown.Id)).CategoryId); // sonraki çalıştırmada denenir
        Assert.False(await db.EnrichmentRuns.AnyAsync(r => r.UserId == u.UserId));
    }
}
