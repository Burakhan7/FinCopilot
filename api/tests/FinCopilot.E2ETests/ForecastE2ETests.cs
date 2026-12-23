using System.Net.Http.Json;
using FinCopilot.Application.Forecast;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP5-5 gerçek Mock verisiyle: Mehmet'in kirası (AHMET YILMAZ, Anadolu maaş hesabından) yılın içinde 32.000'den 41.600'e çıktı;
/// tahmin sonraki aylarda yeni seviyeyi, kiranın ödendiği hesaptan kullanmalı. Hesaplar + dağıtılmamış = toplam.
/// </summary>
[Collection(E2ECollection.Name)]
public class ForecastE2ETests(E2EEnvironment env)
{
    private const string Mehmet = "10000000214";

    [Fact]
    public async Task Rent_after_the_raise_is_forecast_at_the_new_level()
    {
        var user = await AppUser.RegisterAsync(env, "Mehmet Kaya", Mehmet);
        var bank = new BankUser(env, Mehmet);
        var started = await user.StartConnectingAsync("9001");
        var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
        Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
        var done = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
            c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, "ilk yükleme");
        Assert.Equal(SyncStatus.Succeeded, done.LastSync!.Status);
        Guid userId;
        await using (var db = env.CreateDbContext())
            userId = await db.Consents.Where(c => c.Id == started.ConsentId).Select(c => c.UserId).SingleAsync();
        await env.WaitForEnrichmentAsync(userId);

        await using var db2 = env.CreateDbContext();
        var rent = await db2.RecurringItems.SingleAsync(r => r.UserId == userId && r.Name.Contains("AHMET YILMAZ"));
        Assert.Equal((RecurringTypes.Rent, 41_600m), (rent.Type, rent.ExpectedAmount));
        var rentAccount = await db2.Transactions.Where(t => t.RecurringItemId == rent.Id).OrderByDescending(t => t.OccurredAt)
            .Select(t => t.AccountId).FirstAsync();

        var f = (await user.Api.GetFromJsonAsync<ForecastDto>("/forecast?days=60"))!;
        var events = f.Events.Where(e => e.Label.Contains("AHMET YILMAZ")).ToList();
        Assert.NotEmpty(events);
        Assert.All(events, e => Assert.Equal((-41_600m, (Guid?)rentAccount), (e.Amount, e.AccountId)));
        Assert.All(f.Days, d => Assert.Equal(d.Total, d.Accounts.Sum(a => a.Balance) + d.Unattributed));

        var safe = (await user.Api.GetFromJsonAsync<SafeToSpendDto>("/safe-to-spend"))!;
        Assert.Equal("salary", safe.PaydaySource);
    }
}
