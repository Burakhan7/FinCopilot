using FinCopilot.Application.Recurring;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP4-5 gerçek Mock verisiyle (altın senaryolar): Ayşe (öğrenci; harçlık kişi transferi, yurt kirası,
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
    public async Task Students_allowance_rent_subscriptions_and_salary_are_recurring_and_own_transfers_stay_out_of_cash_flow()
    {
        var userId = await ConnectAsync("Ayşe Yılmaz", Ayse, "9001", "9002");
        await using var db = env.CreateDbContext();
        var items = await db.RecurringItems.Where(r => r.UserId == userId).ToListAsync();
        RecurringItem Named(string name) => Assert.Single(items, r => r.Name.Contains(name, StringComparison.OrdinalIgnoreCase));

        var allowance = Named("HATICE YILMAZ");
        // Tutarlar Mock'ta güne bağlı rastgele: değişkenlik ve tahmin tutarı birim testinde (sabit seriyle), burada değil.
        Assert.Equal((RecurringTypes.TransferIn, 30, "A"), (allowance.Type, allowance.PeriodDays, allowance.Direction));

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
        // D19: gelen bacak kalem olmaz; giden bacak own_transfer kalemine bağlanır, iki bacak da bağlı hesaplarda
        // göründüğü için kalem nakit akışına girmez (toplam değişmez).
        Assert.All(own.Where(t => t.Direction == "A"), t => Assert.Null(t.RecurringItemId));
        var outgoing = own.Where(t => t.Direction == "B" && t.RecurringItemId != null).ToList();
        Assert.NotEmpty(outgoing);
        var ownItems = items.Where(r => outgoing.Any(t => t.RecurringItemId == r.Id)).ToList();
        Assert.All(ownItems, r => Assert.Equal((RecurringTypes.OwnTransfer, RecurringNames.OwnTransfer), (r.Type, r.Name)));
        var hidden = await OwnTransferLegs.BothLegsVisibleAsync(db, userId, ownItems, CancellationToken.None);
        Assert.All(ownItems, r => Assert.Contains(r.Id, hidden));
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
        // D22: Bağ-Kur primi ve 3 aylık geçici vergi vergi/SGK kalemi. Tutarın değişken çıkması Mock
        // verisinin gününe bağlı, burada denetlenmez (birim testinde sabit seriyle).
        var bagkur = Assert.Single(items, r => r.Name.Contains("SOSYAL GUVENLIK", StringComparison.OrdinalIgnoreCase));
        Assert.Equal((RecurringTypes.Tax, 30), (bagkur.Type, bagkur.PeriodDays));
        var tax = Assert.Single(items, r => r.Name.Contains("GELIR IDARESI", StringComparison.OrdinalIgnoreCase));
        Assert.Equal((RecurringTypes.Tax, 90, 17), (tax.Type, tax.PeriodDays, tax.DayOfMonth));
    }
}
