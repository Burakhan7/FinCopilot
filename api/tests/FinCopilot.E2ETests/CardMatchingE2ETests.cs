using System.Net.Http.Json;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Consents;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace FinCopilot.E2ETests;

/// <summary>
/// İP4-3d-10 gerçek Mock verisiyle: Mock'un iade senaryosu kullanıcısı (Deniz; hesap Anadolu 9001, kredi kartı Ege 9002,
/// kart başka bankadan FAST ile ödenir). Tam, iki parça kısmi, sonraki aya düşen ve taksitli alışverişin 2. ayında tam
/// iade, alışverişi olmayan bir iade.
/// </summary>
[Collection(E2ECollection.Name)]
public class CardMatchingE2ETests(E2EEnvironment env, ITestOutputHelper output)
{
    private const string Deniz = "10000000528";

    private async Task<Guid> ConnectAsync(AppUser user, BankUser bank, string hhsKod)
    {
        var started = await user.StartConnectingAsync(hhsKod);
        var link = await bank.CompleteRedirectGkdAsync(started.GkdUrl!);
        Assert.Equal("K", (await user.ReturnFromBankAsync(started.ConsentId, link)).RizaDrm);
        var done = await Eventually.GetAsync(() => user.ConsentAsync(started.ConsentId),
            c => c.LastSync is { Kind: SyncKind.Backfill, Status: SyncStatus.Succeeded or SyncStatus.Failed }, $"ilk yükleme {hhsKod}");
        Assert.Equal(SyncStatus.Succeeded, done.LastSync!.Status);
        return started.ConsentId;
    }

    [Fact]
    public async Task Payments_refunds_and_installments_are_matched_on_mock_data()
    {
        var user = await AppUser.RegisterAsync(env, "Deniz Arslan", Deniz);
        var bank = new BankUser(env, Deniz);
        var accountConsent = await ConnectAsync(user, bank, "9001");
        await ConnectAsync(user, bank, "9002");
        var cards = (await user.Api.GetFromJsonAsync<List<CardDto>>("/cards"))!;
        var cardId = Assert.Single(cards).Id;

        await using var db = env.CreateDbContext();
        var userId = await db.Cards.Where(c => c.Id == cardId).Select(c => c.UserId).SingleAsync();
        // Eşleştirme ve kategorizasyon senkron sonrası işte (İP4-4, Hangfire).
        await env.WaitForEnrichmentAsync(userId);

        // İadeler: 5 eşleşen, 1 alışverişsiz; taksitli alışverişin kalan 4 taksiti iptal.
        var rows = await db.CardTransactions.AsNoTracking().Where(m => m.CardId == cardId).ToListAsync();
        var refunds = rows.Where(m => m.Direction == "A" && m.Mcc != null).ToList();
        Assert.Equal((5, 1), (refunds.Count(r => r.RefundOfCardTransactionId is not null), refunds.Count(r => r.RefundOfCardTransactionId is null)));
        Assert.Equal(4, await db.Installments.CountAsync(i => i.CardId == cardId && i.IsCancelled));
        foreach (var r in refunds.Where(r => r.RefundOfCardTransactionId is not null))
        {
            var p = rows.Single(m => m.Id == r.RefundOfCardTransactionId);
            Assert.Equal((p.CategoryId, p.OccurredAt), (r.CategoryId, r.SpendingAt)); // orijinalin kategorisi ve dönemi
            Assert.NotNull(p.CategoryId);
        }
        var amazon = Assert.Single(refunds, r => r.RefundOfCardTransactionId is null);
        Assert.Equal(CategoryCatalog.IdOf("iade"), amazon.CategoryId);
        Assert.Equal([amazon.Id], await SpendingScope.UnmatchedRefunds(db, userId).Select(m => m.Id).ToListAsync());

        // KK ödemesi: hesaptan (Anadolu) başka bankanın kartına FAST; kartta görünen her ödeme eşleşir. Kart hareketleri
        // dönem dönem gelir, hesap hareketleri rızanın başından (gerçek saatle şimdi − 365 gün); Mock'un geçmişi ise o günün
        // başından başlar ve ödemenin iki tarafını aynı gün yazar. Rızanın başladığı günün (ve öncesinin, TR) ödemesinin
        // hesap tarafı saate göre gelmeyebilir: beklentiden çıkar; diğer her ödeme eşleşmeli.
        DateTimeOffset consentFrom;
        await using (var cdb = env.CreateDbContext())
            consentFrom = (await cdb.Consents.Where(c => c.Id == accountConsent).Select(c => c.HesapIslBslZmn).SingleAsync())!.Value;
        var firstDay = DateOnly.FromDateTime(consentFrom.ToOffset(TimeSpan.FromHours(3)).DateTime);
        var allPayments = rows.Where(m => m.Direction == "A" && m.Mcc == null).ToList();
        var cardPayments = allPayments.Where(m => DateOnly.FromDateTime(m.OccurredAt.ToOffset(TimeSpan.FromHours(3)).DateTime) > firstDay).ToList();
        output.WriteLine($"KK ödemesi: kartta {allPayments.Count}, rızanın ilk günü ({firstDay:yyyy-MM-dd}) ve öncesi olduğu için " +
                         $"beklentiden çıkarılan {allPayments.Count - cardPayments.Count}");
        Assert.NotEmpty(cardPayments);
        Assert.All(cardPayments, m => Assert.NotNull(m.MatchedTransactionId));
        Assert.All(cardPayments, m => Assert.Equal(CategoryCatalog.IdOf("kredi-karti-odemesi"), m.CategoryId));

        // Harcama: ödemeler yok (transfer), eşleşen iadeler alışverişin döneminden düşer, çift sayım yok.
        var expenses = await SpendingScope.Expenses(db, userId).ToListAsync();
        var cardExpenses = expenses.Where(e => e.Source == "card").ToList();
        var matchedRefunds = refunds.Where(r => r.RefundOfCardTransactionId is not null).ToList();
        Assert.Equal(rows.Where(m => m.Direction == "B").Sum(m => m.Amount) - matchedRefunds.Sum(r => r.Amount), cardExpenses.Sum(e => e.Amount));
        decimal Net(string merchant) => cardExpenses.Where(e => rows.Single(m => m.Id == e.Id).DescriptionRaw == merchant).Sum(e => e.Amount);

        // Kişiye havale transfer (harcama değil); masrafı transferin türüyle ve karşı tarafsız ayrı satırlarda gelir
        // ("… REFERANSLI HAVALE KOMISYONU TAHSILATI"): banka masrafı, kişi transferi değil. Hesaptaki tek harcama bunlar.
        var accountRows = await db.Transactions.AsNoTracking()
            .Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.UserId == userId) && t.IslTur == "HAVALE").ToListAsync();
        var feeLines = accountRows.Where(t => t.DescriptionRaw?.Contains(" REFERANSLI HAVALE") == true).ToList();
        Assert.NotEmpty(feeLines);
        Assert.All(feeLines, t => Assert.Equal(CategoryCatalog.IdOf("banka-masrafi"), t.CategoryId));
        Assert.All(accountRows.Except(feeLines), t => Assert.Equal(CategoryCatalog.IdOf("transfer-giden"), t.CategoryId));
        Assert.Equal(feeLines.Select(t => t.Id).Order(),
            expenses.Where(e => e.Source == "account" && accountRows.Any(t => t.Id == e.Id)).Select(e => e.Id).Order());

        // Düzenli kalem (İP4-5): 12 taksitli kredi loan (bitti → inactive), kişiye aylık havale transfer_out; KK ödemesi
        // (FAST ile başka bankanın kartına) düzenli kalem değil.
        var items = await db.RecurringItems.Where(r => r.UserId == userId).ToListAsync();
        var loan = Assert.Single(items, r => r.Type == RecurringTypes.Loan);
        Assert.Equal((RecurringActivity.Inactive, 4250m, 0.02m), (loan.Activity, loan.ExpectedAmount, loan.AmountTolerance));
        Assert.Equal(RecurringTypes.TransferOut, Assert.Single(items, r => r.Name.Contains("SELIN ARSLAN")).Type);
        // Kredi taksiti kesin kaynaktan kredi-odemesi (gider, transfer değil) ve hepsi loan kalemine bağlı.
        var installments = await db.Transactions.AsNoTracking().Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.UserId == userId)
            && t.IslTur == "KREDI_ODEMESI").ToListAsync();
        Assert.NotEmpty(installments);
        Assert.All(installments, t => Assert.Equal((CategoryCatalog.IdOf("kredi-odemesi"), CategorySource.IslTur, loan.Id),
            (t.CategoryId!.Value, t.CategorySource, t.RecurringItemId!.Value)));
        var ccPayments = await db.Transactions.AsNoTracking().Where(t => db.Accounts.Any(a => a.Id == t.AccountId && a.UserId == userId)
            && t.CategoryId == CategoryCatalog.IdOf("kredi-karti-odemesi")).ToListAsync();
        Assert.NotEmpty(ccPayments);
        Assert.All(ccPayments, t => Assert.Null(t.RecurringItemId));
        Assert.Equal(0m, Net("LC WAIKIKI ALSANCAK"));
        Assert.Equal(1000m, Net("BOYNER KONAK"));
        Assert.Equal(0m, Net("KOCTAS BORNOVA"));
        Assert.Equal(0m, Net("TEKNOSA KARSIYAKA"));

        // Tahmin: iade edilen taksitli alışverişin kalan taksitleri ne bankanın planında (08) ne türetilen planda.
        var teknosa = rows.Single(m => m.DescriptionRaw == "TEKNOSA KARSIYAKA" && m.InstallmentPeriod == 1);
        var plan = await db.Installments.Where(i => i.CardTransactionId == teknosa.Id).OrderBy(i => i.InstallmentNo).ToListAsync();
        Assert.Equal([false, false, true, true, true, true], plan.Select(i => i.IsCancelled));
        var ikeaPer = rows.First(m => m.DescriptionRaw == "IKEA BORNOVA").Amount;
        var schedule = await db.CardInstallmentSchedules.Where(s => s.CardId == cardId).ToListAsync();
        Assert.NotEmpty(schedule);
        Assert.All(schedule, s => Assert.Equal(ikeaPer, s.Amount));
    }
}
