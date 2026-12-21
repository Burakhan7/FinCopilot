using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP4-5 gerçek Mock verisiyle (altın senaryolar): Ayşe (öğrenci; harçlık değişken tutarlı kişi transferi, yurt kirası,
/// abonelikler, maaş, kendi hesapları arası) ve Zeynep (kişiye kira FAST'i, islAmc'nin bir kısmı 99; Bağ-Kur).
/// Mehmet'in kira artışı birim testinde aynı tutarlarla (Mehmet başka E2E senaryosunda kayıtlı).
/// </summary>
[Collection(E2ECollection.Name)]
public class RecurringE2ETests(E2EEnvironment env)
{
    private const string Ayse = "10000000146", Zeynep = "10000000382";

    private async Task<Guid> ConnectAsync(string fullName, string tckn, params string[] banks)
    {
        var user = await AppUser.RegisterAsync(env, fullName, tckn);
        var bank = new BankUser(env, tckn);
        Guid consentId = default;
        foreach (var hhs in banks)
        {
            var started = await user.StartConnectingAsync(hhs);
            var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
            Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
            var done = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
                c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, $"ilk yükleme {hhs}");
            Assert.Equal(SyncStatus.Succeeded, done.LastSync!.Status);
            consentId = started.ConsentId;
        }
        await using var db = env.CreateDbContext();
        var userId = await db.Consents.Where(c => c.Id == consentId).Select(c => c.UserId).SingleAsync();
        await env.WaitForEnrichmentAsync(userId);
        return userId;
    }

    [Fact]
    public async Task Students_allowance_rent_subscriptions_and_salary_are_recurring_but_own_transfers_are_not()
    {
        var userId = await ConnectAsync("Ayşe Yılmaz", Ayse, "9001", "9002");
        await using var db = env.CreateDbContext();
        var items = await db.RecurringItems.Where(r => r.UserId == userId).ToListAsync();
        RecurringItem Named(string name) => Assert.Single(items, r => r.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

        var allowance = Named("HATICE YILMAZ");
        Assert.Equal((RecurringTypes.TransferIn, 30, "A", true), (allowance.Type, allowance.PeriodDays, allowance.Direction, allowance.AmountVariable));
        var last3 = await db.Transactions.Where(t => t.RecurringItemId == allowance.Id).OrderByDescending(t => t.OccurredAt)
            .Take(3).Select(t => t.Amount).ToListAsync();
        Assert.Equal(last3.Min(), allowance.ForecastAmount); // değişken gelir: son 3'ün en düşüğü

        Assert.Equal(RecurringTypes.Rent, Named("YURDU").Type);
        Assert.Equal(RecurringTypes.Salary, Named("LEZZET KAFE").Type);
        foreach (var sub in new[] { "SPOTIFY", "NETFLIX" })
        {
            var item = Named(sub);
            Assert.Equal((RecurringTypes.Subscription, 30), (item.Type, item.PeriodDays));
            Assert.True(await db.CardTransactions.AnyAsync(m => m.RecurringItemId == item.Id));
        }

        var own = await db.Transactions.Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.UserId == userId)
            && t.CategoryId == CategoryCatalog.IdOf("kendi-hesaplari-arasi")).ToListAsync();
        Assert.NotEmpty(own);
        Assert.All(own, t => Assert.Null(t.RecurringItemId));
        Assert.All(items, r => Assert.Equal(RecurringStatus.Suggested, r.Status));
    }

    [Fact]
    public async Task Rent_to_a_person_with_partly_missing_purpose_code_is_rent()
    {
        var userId = await ConnectAsync("Zeynep Demir", Zeynep, "9002");
        await using var db = env.CreateDbContext();
        var items = await db.RecurringItems.Where(r => r.UserId == userId).ToListAsync();
        var rent = Assert.Single(items, r => r.Name.Contains("SELIN AKSOY", StringComparison.OrdinalIgnoreCase));
        Assert.Equal((RecurringTypes.Rent, false, 22000m), (rent.Type, rent.AmountVariable, rent.ExpectedAmount));
        Assert.StartsWith("iban:", rent.CounterpartyKey);
        var rows = await db.Transactions.Where(t => t.RecurringItemId == rent.Id).ToListAsync();
        Assert.Contains(rows, t => t.IslAmc == "99"); // amaç kodu olmayan kira da aynı kalemde
        Assert.Contains(items, r => r.Name.Contains("SOSYAL GUVENLIK", StringComparison.OrdinalIgnoreCase)); // Bağ-Kur
    }
}
