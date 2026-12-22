using System.Net;
using System.Net.Http.Json;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Kmh;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Outputs;
using FinCopilot.Domain.Rules;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>
/// İP5-4 uçları. Örnek veri (SyncTests.SampleData): A2 KMH'de (−250), A1 vadesiz; testte A1'e güncel 20.000 TL bakiye görüntüsü
/// eklenir (kaynak hesap). 250 TL, gelir yok → 30 gün: 250 × 0,0425 = 10,63 faiz + 1,59 × 2 vergi = 13,81 TL kazanç.
/// </summary>
[Collection(ApiCollection.Name)]
public class KmhTests(ApiFactory factory)
{
    private const decimal Gain = 13.81m;

    private async Task<(HttpClient Client, Guid UserId, Guid KmhAccount, Guid Source)> ConnectedUserAsync()
    {
        var client = await factory.RegisteredClientWithTcknAsync();
        var created = await (await client.PostAsJsonAsync("/consents", new { hhsKod = ApiFactory.TestBankCode })).Content.ReadFromJsonAsync<CreateConsentResult>();
        var uri = new Uri(created!.GkdUrl!);
        var rizaNo = uri.AbsolutePath.Split('/').Last();
        factory.Hhs.Consents[rizaNo].Data = SyncTests.SampleData(DateTimeOffset.UtcNow);
        (await client.PostAsJsonAsync($"/consents/{created.ConsentId}/callback", new
        {
            rizaNo, drmKod = QueryHelpers.ParseQuery(uri.Query)["drmKod"].ToString(), yetKod = factory.Hhs.Authorize(rizaNo),
        })).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<SyncService>().BackfillAsync(created.ConsentId, default);

        await using var db = factory.CreateDbContext();
        var userId = (await db.Consents.SingleAsync(c => c.Id == created.ConsentId)).UserId;
        var accounts = await db.Accounts.Where(a => a.UserId == userId).ToDictionaryAsync(a => a.HspRef, a => a.Id);
        db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = accounts["A1"], BkyTtr = 20_000m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow, Source = "sync" });
        await db.SaveChangesAsync();
        return (client, userId, accounts["A2"], accounts["A1"]);
    }

    private static async Task<KmhAccountDto> KmhAsync(HttpClient client, Guid account) =>
        (await client.GetFromJsonAsync<KmhOverviewDto>("/kmh"))!.Accounts.Single(a => a.AccountId == account);

    private async Task AddIncomeAsync(Guid account, decimal amount, DateTimeOffset at, string category)
    {
        await using var db = factory.CreateDbContext();
        db.Add(new Transaction
        {
            Id = Guid.NewGuid(), AccountId = account, IslNo = "IN-" + Guid.NewGuid().ToString("N")[..8], Amount = amount, Currency = "TRY",
            Direction = "A", OccurredAt = at, DescriptionRaw = "GELEN", CategoryId = CategoryCatalog.IdOf(category), CategorySource = "rule",
        });
        await db.SaveChangesAsync();
    }

    private async Task<int> EvaluateAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<KmhSavingsEvaluator>().RunAsync(userId, default);
    }

    private async Task ShiftRecommendationAsync(Guid id, int days)
    {
        await using var db = factory.CreateDbContext();
        await db.KmhRecommendations.Where(r => r.Id == id).ExecuteUpdateAsync(u => u.SetProperty(r => r.ShownAt, r => r.ShownAt.AddDays(days)));
    }

    [Fact]
    public async Task Reports_usage_and_shows_one_transfer_recommendation()
    {
        var (client, _, kmh, source) = await ConnectedUserAsync();

        var a = await KmhAsync(client, kmh);
        Assert.True(a.InKmh);
        Assert.Equal(-250m, a.Balance);
        Assert.True(a.Current.NegativeDays > 0);
        Assert.Equal(0.0425m, a.Current.MonthlyRate);
        var r = a.Rescue!;
        Assert.Equal((KmhRescueKind.Transfer, 250m, 30, true, Gain), (r.Kind, r.Transfer, r.Days, r.HorizonAssumed, r.Gain));
        Assert.Equal(source, Assert.Single(r.Steps).AccountId);
        Assert.Contains("30 gün varsayıldı", r.Explanation);

        // Aynı öneri tekrar gösterilince yeni kayıt açılmaz.
        Assert.Equal(r.RecommendationId, (await KmhAsync(client, kmh)).Rescue!.RecommendationId);
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.KmhRecommendations.CountAsync(x => x.AccountId == kmh));
    }

    [Fact]
    public async Task Own_transfer_within_window_writes_savings_once()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        var rec = (await KmhAsync(client, kmh)).Rescue!.RecommendationId!.Value;
        await AddIncomeAsync(kmh, 250m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");

        Assert.Equal(1, await EvaluateAsync(userId));
        Assert.Equal(0, await EvaluateAsync(userId));

        await using var db = factory.CreateDbContext();
        var ev = await db.SavingsEvents.SingleAsync(e => e.UserId == userId);
        Assert.Equal(("kmh", Gain), (ev.Type, ev.AmountSaved));
        Assert.Contains(rec.ToString(), ev.Evidence);
        Assert.Equal(KmhRecommendationStatus.Realized, (await db.KmhRecommendations.SingleAsync(x => x.Id == rec)).Status);
    }

    [Fact]
    public async Task Partial_transfer_gives_proportional_savings()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        await KmhAsync(client, kmh);
        await AddIncomeAsync(kmh, 100m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");

        await EvaluateAsync(userId);

        await using var db = factory.CreateDbContext();
        // 13,81 × 100 / 250 = 5,52
        Assert.Equal(5.52m, (await db.SavingsEvents.SingleAsync(e => e.UserId == userId)).AmountSaved);
    }

    [Fact]
    public async Task Salary_closing_or_transfer_after_the_window_writes_nothing()
    {
        var (client, userId, kmh, _) = await ConnectedUserAsync();
        await KmhAsync(client, kmh);
        await AddIncomeAsync(kmh, 5_000m, DateTimeOffset.UtcNow.AddMinutes(1), "maas");
        Assert.Equal(0, await EvaluateAsync(userId));

        var (client2, user2, kmh2, _) = await ConnectedUserAsync();
        var rec = (await KmhAsync(client2, kmh2)).Rescue!.RecommendationId!.Value;
        await ShiftRecommendationAsync(rec, -4); // aktarım 4. günde
        await AddIncomeAsync(kmh2, 250m, DateTimeOffset.UtcNow.AddMinutes(1), "kendi-hesaplari-arasi");
        Assert.Equal(0, await EvaluateAsync(user2));

        await using var db = factory.CreateDbContext();
        Assert.False(await db.SavingsEvents.AnyAsync(e => e.UserId == userId || e.UserId == user2));
        Assert.Equal(KmhRecommendationStatus.Expired, (await db.KmhRecommendations.SingleAsync(x => x.Id == rec)).Status);
    }

    [Fact]
    public async Task Snapshot_that_disagrees_with_rebuilt_balance_marks_the_period_approximate()
    {
        var (client, _, kmh, _) = await ConnectedUserAsync();
        Assert.Null((await KmhAsync(client, kmh)).ApproximateReason);

        // Dün −250 olması gereken bakiye bankada −200 görünüyor: arada eksik hareket var.
        await using (var db = factory.CreateDbContext())
        {
            db.Add(new BalanceSnapshot { Id = Guid.NewGuid(), AccountId = kmh, BkyTtr = -200m, ParaBirimi = "TRY", BkyZmn = DateTimeOffset.UtcNow.AddDays(-1), Source = "sync" });
            await db.SaveChangesAsync();
        }

        var a = await KmhAsync(client, kmh);
        Assert.Contains("50,00 TL", a.ApproximateReason);
        Assert.True(a.Current.Approximate);
    }

    [Fact]
    public async Task Requires_login_and_lists_nothing_without_accounts()
    {
        Assert.Empty((await (await factory.RegisteredClientAsync()).GetFromJsonAsync<KmhOverviewDto>("/kmh"))!.Accounts);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/kmh")).StatusCode);
    }
}
