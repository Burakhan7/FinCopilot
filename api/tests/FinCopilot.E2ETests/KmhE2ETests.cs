using System.Net.Http.Json;
using FinCopilot.Application.Kmh;
using FinCopilot.Domain.Consents;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP5-4 altın senaryo: Zeynep'in Marmara (9003) esnek hesabı yılda birkaç ay KMH'de; Mock her ay sonu gün sonu eksi
/// bakiyelerinden faiz + BSMV + KKDF tahakkuk ettirir. Geriye kurulan bakiyelerle tahmin bankanın satırına eşit olmalı.
/// </summary>
[Collection(E2ECollection.Name)]
public class KmhE2ETests(E2EEnvironment env)
{
    private const string Zeynep = "10000000382";

    [Fact]
    public async Task Estimated_kmh_interest_matches_the_banks_accrual()
    {
        var user = await AppUser.RegisterAsync(env, "Zeynep Demir", Zeynep);
        var bank = new BankUser(env, Zeynep);
        var started = await user.StartConnectingAsync("9003");
        var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
        Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
        var done = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
            c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, "ilk yükleme");
        Assert.Equal(SyncStatus.Succeeded, done.LastSync!.Status);
        await using (var db = env.CreateDbContext())
            await env.WaitForEnrichmentAsync(await db.Consents.Where(c => c.Id == started.ConsentId).Select(c => c.UserId).SingleAsync());

        var kmh = (await user.Api.GetFromJsonAsync<KmhOverviewDto>("/kmh"))!;
        var account = Assert.Single(kmh.InKmh.Concat(kmh.PastUse), a => a.History.Count > 0);
        // Ödenen faiz bankanın faiz satırlarından: son 12 aydaki tahakkukların toplamı.
        Assert.Equal("bank", account.Paid.Source);
        Assert.Equal(account.History.Where(h => h.Estimate.To >= account.Paid.From).Sum(h => h.Actual ?? 0), account.Paid.Total);
        Assert.True(kmh.PaidTotal >= account.Paid.Total);
        Assert.Null(account.ApproximateReason);
        var months = account.History.Where(h => h.Actual is not null).ToList();
        Assert.True(months.Count >= 3, $"tahakkuklu ay {months.Count}");
        Assert.All(months, h =>
        {
            Assert.False(h.Estimate.Approximate);
            Assert.Equal((h.ActualInterest, h.ActualTaxes), (h.Estimate.Interest, h.Estimate.Taxes));
        });
    }
}
