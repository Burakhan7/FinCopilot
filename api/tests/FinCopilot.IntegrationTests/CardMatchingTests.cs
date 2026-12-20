using FinCopilot.Application.BankData;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>KK ödemesi, iade ve taksit eşleştirmeleri (İP4-3d-10) gerçek DB ile. İşyeri adları uydurma (ZQX…).</summary>
[Collection(ApiCollection.Name)]
public class CardMatchingTests(ApiFactory factory)
{
    private static readonly TimeSpan Tr = TimeSpan.FromHours(3);
    private static DateTimeOffset D(int month, int day, int hour = 14) => new(2026, month, day, hour, 0, 0, Tr);

    private sealed record Seeded(Guid UserId, Guid Account, Guid Card);

    /// <summary>Hesap Anadolu Bank'ta (9001), kredi kartı Marmara Bank'ta (9003): ödeme bankalar arası.</summary>
    private async Task<Seeded> SeedAsync()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        Consent C(string bank) => new()
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = bank, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        var (c1, c3) = (C("9001"), C("9003"));
        var account = new Account
        {
            Id = Guid.NewGuid(), UserId = user.Id, ConsentId = c1.Id, HhsKod = "9001", HspRef = "H1", ParaBirimi = "TRY", HspShb = "MEHMET KAYA",
        };
        var card = new Card
        {
            Id = Guid.NewGuid(), UserId = user.Id, ConsentId = c3.Id, HhsKod = "9003", KartRef = "K1", KartTipi = "K", SonNo = "1029",
        };
        await using var db = factory.CreateDbContext();
        db.AddRange(user, c1, c3, account, card);
        await db.SaveChangesAsync();
        return new(user.Id, account.Id, card.Id);
    }

    private static Transaction Acc(Guid account, string isl, decimal amount, DateTimeOffset at, string islTur, string desc, string? party = null) => new()
    {
        Id = Guid.NewGuid(), AccountId = account, IslNo = isl, Amount = amount, Currency = "TRY", Direction = "B",
        IslTur = islTur, IslAmc = "99", DescriptionRaw = desc, CounterpartyName = party, OccurredAt = at,
    };

    private static CardTransaction Card(Guid card, string no, string direction, decimal amount, DateTimeOffset at, string desc,
        string? mcc = null, int count = 1, int? period = null, decimal? total = null) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = no, Amount = amount, Currency = "TRY", Direction = direction,
        DescriptionRaw = desc, Mcc = mcc, OccurredAt = at, DonemDegeri = 0,
        InstallmentCount = count, InstallmentPeriod = period, TotalInstallmentAmount = total,
    };

    private async Task AddAsync(params object[] rows)
    {
        await using var db = factory.CreateDbContext();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    private async Task<MatchingResult> RunAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<MatchingPipeline>().RunAsync(userId, CancellationToken.None);
        await scope.ServiceProvider.GetRequiredService<RuleCategorizer>().CategorizeAsync(userId, CancellationToken.None);
        return result;
    }

    private async Task<Dictionary<string, decimal>> ExpensesByMonthAsync(Guid userId)
    {
        await using var db = factory.CreateDbContext();
        var rows = await SpendingScope.Expenses(db, userId).ToListAsync();
        return rows.GroupBy(e => e.At.ToOffset(Tr).ToString("yyyy-MM")).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
    }

    [Fact]
    public async Task Card_payments_match_across_banks_and_are_not_spending()
    {
        var u = await SeedAsync();
        var kk = Acc(u.Account, "1", 5000m, D(11, 2), "KK_ODEMESI", "KREDI KARTI ODEMESI BONUS ****1029");
        var kkCard = Card(u.Card, "P1", "A", 5000m, D(11, 3, 23), "ODEMENIZ ICIN TESEKKUR EDERIZ");
        var fast = Acc(u.Account, "2", 3000m, D(11, 6), "FAST", "FAST - MARMARA BANK A.S.", "MARMARA BANK A.S.");
        var fastCard = Card(u.Card, "P2", "A", 3000m, D(11, 8, 9), "HESAPTAN AKTARIM"); // ödeme sözcüğü yok
        var person = Acc(u.Account, "3", 2000m, D(11, 10), "FAST", "FAST - AYSE DEMIR - borc", "AYSE DEMIR");
        var personCard = Card(u.Card, "P3", "A", 2000m, D(11, 10, 20), "ODEMENIZ ICIN TESEKKUR EDERIZ");
        var twinA = Acc(u.Account, "4", 1500m, D(11, 20), "KK_ODEMESI", "KREDI KARTI ODEMESI");
        var twinB = Acc(u.Account, "5", 1500m, D(11, 20), "FAST", "FAST - MARMARA BANK A.S.", "MARMARA BANK A.S.");
        var twinCard = Card(u.Card, "P4", "A", 1500m, D(11, 21), "ODEMENIZ ICIN TESEKKUR EDERIZ");
        var refundLike = Acc(u.Account, "6", 700m, D(11, 24), "FAST", "FAST - KART ODEME");
        var refund = Card(u.Card, "R1", "A", 700m, D(11, 24), "ZQX BOYNER", "5651"); // iade: MCC'li, ödeme sanılmaz
        var purchase = Card(u.Card, "S1", "B", 900m, D(11, 4), "ZQX BOYNER", "5651");
        // Kendi adına FAST, kart sözcüğü/son 4 yok: ödeme sayılmaz, kendi hesapları arası kalır.
        var own = Acc(u.Account, "7", 2500m, D(11, 26), "FAST", "FAST - MEHMET KAYA - HESAPLARIM ARASI", "MEHMET KAYA");
        var ownCard = Card(u.Card, "P5", "A", 2500m, D(11, 26, 23), "ODEMENIZ ICIN TESEKKUR EDERIZ");
        await AddAsync(kk, kkCard, fast, fastCard, person, personCard, twinA, twinB, twinCard, refundLike, refund, purchase, own, ownCard);

        var result = await RunAsync(u.UserId);

        Assert.Equal(new CardPaymentMatchResult(2), result.Payments);
        await using var db = factory.CreateDbContext();
        var acc = await db.Transactions.Where(t => t.AccountId == u.Account).ToDictionaryAsync(t => t.IslNo);
        var card = await db.CardTransactions.Where(m => m.CardId == u.Card).ToDictionaryAsync(m => m.IslemNo);
        Assert.Equal(kk.Id, card["P1"].MatchedTransactionId);
        Assert.Equal(fast.Id, card["P2"].MatchedTransactionId);
        Assert.All(new[] { "P3", "P4", "R1" }, no => Assert.Null(card[no].MatchedTransactionId));
        var ccPayment = CategoryCatalog.IdOf("kredi-karti-odemesi");
        foreach (var t in new[] { acc["1"], acc["2"] })
            Assert.Equal((TransactionMatchSource.CardPayment, ccPayment, CategorySource.Match, "eşleşme: kart ödemesi ****1029"),
                (t.MatchSource, t.CategoryId, t.CategorySource, t.CategoryReason));
        Assert.Equal((ccPayment, CategorySource.Match), (card["P2"].CategoryId, card["P2"].CategorySource));
        Assert.Null(acc["3"].MatchSource);
        Assert.NotEqual(ccPayment, acc["3"].CategoryId); // kişiye transfer
        Assert.Null(acc["5"].MatchSource); // iki aday → eşleşme yok
        Assert.Equal((null, CategoryCatalog.IdOf("kendi-hesaplari-arasi")), (acc["7"].MatchSource, acc["7"].CategoryId));
        Assert.Null(card["P5"].MatchedTransactionId);

        // Eşleşen ödemeler harcama değil (iki taraf da transfer); 700'lük iade ödeme sanılmadı.
        var expenses = await SpendingScope.Expenses(db, u.UserId).ToListAsync();
        Assert.DoesNotContain(expenses, e => e.Id == kk.Id || e.Id == fast.Id || e.Id == kkCard.Id || e.Id == fastCard.Id);
        Assert.Contains(expenses, e => e.Id == refund.Id && e.Amount == -700m && e.IsRefund);

        // İkinci çalıştırma bir şey değiştirmez.
        Assert.Equal(new CardPaymentMatchResult(0), (await RunAsync(u.UserId)).Payments);
    }

    [Fact]
    public async Task Refunds_take_the_purchase_category_and_reduce_its_period()
    {
        var u = await SeedAsync();
        await AddAsync(
            Card(u.Card, "S1", "B", 2400m, D(11, 5), "ZQX BUTIK", "5651"),
            Card(u.Card, "R1", "A", 2400m, D(11, 9), "ZQX BUTIK", "5651"), // aynı ay, tam iade
            Card(u.Card, "S2", "B", 1000m, D(11, 27), "ZQX MAGAZA", "5651"),
            Card(u.Card, "R2", "A", 1000m, D(12, 4), "ZQX MAGAZA", "5651"), // sonraki ay iade
            Card(u.Card, "S3", "B", 1000m, D(11, 10), "ZQX SPOR", "5651"),
            Card(u.Card, "R3", "A", 600m, D(11, 12), "ZQX SPOR", "5651"), // iki kısmi iade
            Card(u.Card, "R4", "A", 400m, D(11, 15), "ZQX SPOR", "5651"),
            Card(u.Card, "R5", "A", 50m, D(11, 16), "ZQX SPOR", "5651"), // toplam orijinali aşar
            Card(u.Card, "R6", "A", 300m, D(11, 20), "ZQX YOK", "5651"), // alışverişi yok
            Card(u.Card, "S4", "B", 500m, D(11, 22), "ZQX KAFE", "5651"));

        var result = await RunAsync(u.UserId);

        Assert.Equal(new RefundMatchResult(4, 2, 0), result.Refunds);
        await using var db = factory.CreateDbContext();
        var rows = await db.CardTransactions.Where(m => m.CardId == u.Card).ToDictionaryAsync(m => m.IslemNo);
        Assert.Equal((rows["S2"].Id, D(11, 27)), (rows["R2"].RefundOfCardTransactionId, rows["R2"].SpendingAt));
        Assert.Equal(rows["S3"].Id, rows["R4"].RefundOfCardTransactionId);
        var giyim = CategoryCatalog.IdOf("giyim");
        Assert.Equal((giyim, CategorySource.Match, "iade: 27.11.2026 alışverişi"), (rows["R2"].CategoryId, rows["R2"].CategorySource, rows["R2"].CategoryReason));
        Assert.Equal(CategoryCatalog.IdOf("iade"), rows["R5"].CategoryId);
        Assert.Equal(CategoryCatalog.IdOf("iade"), rows["R6"].CategoryId);

        // Kasım neti yalnız iade edilmeyen 500; Aralık'taki iade Kasım'a yazıldı, Aralık etkilenmedi.
        var byMonth = await ExpensesByMonthAsync(u.UserId);
        Assert.Equal(new Dictionary<string, decimal> { ["2026-11"] = 500m }, byMonth);
        var unmatched = await SpendingScope.UnmatchedRefunds(db, u.UserId).Select(m => m.IslemNo).OrderBy(x => x).ToListAsync();
        Assert.Equal(["R5", "R6"], unmatched); // gelir toplamına girmez, ayrı gösterilir
        Assert.DoesNotContain(await SpendingScope.RecurringCandidateCardRows(db, u.UserId).Select(m => m.Direction).ToListAsync(), d => d == "A");
    }

    [Fact]
    public async Task Debit_card_refund_counts_once_and_reduces_the_purchase_category()
    {
        var u = await SeedAsync();
        var debit = new Card
        {
            Id = Guid.NewGuid(), UserId = u.UserId, ConsentId = await ConsentOfAsync(u.Account), HhsKod = "9001", KartRef = "B1", KartTipi = "B",
        };
        static string Pos(string m) => $"POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : {m} MUTABAKAT : 123456";
        var buy = Acc(u.Account, "1", 800m, D(11, 3), "UYE_ISYERI_ISLEMLERI", Pos("ZQX BUTIK"));
        var back = Acc(u.Account, "2", 800m, D(11, 8), "UYE_ISYERI_ISLEMLERI", Pos("ZQX BUTIK"));
        back.Direction = "A";
        var lone = Acc(u.Account, "3", 120m, D(11, 9), "UYE_ISYERI_ISLEMLERI", Pos("ZQX YOK"));
        lone.Direction = "A";
        var buy09 = Card(debit.Id, "D1", "B", 800m, D(11, 3), "ZQX BUTIK", "5651");
        var back09 = Card(debit.Id, "D2", "A", 800m, D(11, 7), "ZQX BUTIK", "5651");
        await AddAsync(debit, buy, back, lone, buy09, back09);

        var result = await RunAsync(u.UserId);

        Assert.Equal(2, result.Debit.Matched); // harcama B↔B, iade A↔A
        Assert.Equal((1, 1), (result.Refunds.Matched, result.Refunds.Unmatched));
        await using var db = factory.CreateDbContext();
        var acc = await db.Transactions.Where(t => t.AccountId == u.Account).ToDictionaryAsync(t => t.IslNo);
        Assert.Equal((back.Id, buy.Id), ((await db.CardTransactions.SingleAsync(m => m.Id == back09.Id)).MatchedTransactionId, acc["2"].RefundOfTransactionId));
        var giyim = CategoryCatalog.IdOf("giyim");
        Assert.Equal((giyim, giyim, CategorySource.Match), (acc["1"].CategoryId, acc["2"].CategoryId, acc["2"].CategorySource));
        Assert.Equal(CategoryCatalog.IdOf("iade"), acc["3"].CategoryId);

        // Tek kez: 09 satırları harcamada yok; iade alışverişin kategorisinden ve gününden düşer.
        var expenses = await SpendingScope.Expenses(db, u.UserId).ToListAsync();
        Assert.Equal([(buy.Id, 800m, giyim), (back.Id, -800m, giyim)],
            expenses.OrderBy(e => e.Amount < 0).Select(e => (e.Id, e.Amount, e.CategoryId!.Value)));
        Assert.Equal(D(11, 3), expenses.Single(e => e.IsRefund).At);
        Assert.Empty(await SpendingScope.Income(db, u.UserId).ToListAsync()); // iade gelir değil
        Assert.Equal([lone.Id], await SpendingScope.UnmatchedDebitRefunds(db, u.UserId).Select(t => t.Id).ToListAsync());
    }

    private async Task<Guid> ConsentOfAsync(Guid accountId)
    {
        await using var db = factory.CreateDbContext();
        return await db.Accounts.Where(a => a.Id == accountId).Select(a => a.ConsentId).SingleAsync();
    }

    [Fact]
    public async Task Installments_follow_the_first_line_and_a_full_refund_cancels_the_rest()
    {
        var u = await SeedAsync();
        await AddAsync(
            Card(u.Card, "T1", "B", 1000m, D(9, 9), "ZQX ELEKTRONIK", "5732", 6, 1, 6000m),
            Card(u.Card, "T2", "B", 1000m, D(9, 21, 0), "ZQX ELEKTRONIK", "5732", 6, 2, 6000m),
            Card(u.Card, "R1", "A", 2000m, D(10, 5), "ZQX ELEKTRONIK", "5732"), // 2. ayda tam iade
            Card(u.Card, "M1", "B", 1000m, D(10, 1), "ZQX MOBILYA", "5712", 3, 1, 3000m));

        var result = await RunAsync(u.UserId);

        Assert.Equal(new InstallmentLinkResult(1, 2), result.Installments);
        Assert.Equal(new RefundMatchResult(1, 0, 4), result.Refunds);
        await using (var db = factory.CreateDbContext())
        {
            var rows = await db.CardTransactions.Where(m => m.CardId == u.Card).ToDictionaryAsync(m => m.IslemNo);
            Assert.Equal(rows["T1"].Id, rows["T2"].InstallmentOfCardTransactionId);
            Assert.Equal(rows["T1"].Id, rows["R1"].RefundOfCardTransactionId);
            var elektronik = CategoryCatalog.IdOf("elektronik");
            Assert.Equal((elektronik, CategorySource.Match, "taksit 2/6: ilk taksitin kategorisi"),
                (rows["T2"].CategoryId, rows["T2"].CategorySource, rows["T2"].CategoryReason));
            Assert.Equal(elektronik, rows["R1"].CategoryId);

            var plan = await db.Installments.Where(i => i.CardId == u.Card).OrderBy(i => i.CardTransactionId == rows["M1"].Id).ThenBy(i => i.InstallmentNo).ToListAsync();
            Assert.Equal(9, plan.Count);
            Assert.Equal([false, false, true, true, true, true, false, false, false], plan.Select(i => i.IsCancelled));
            Assert.Equal(new DateOnly(2026, 12, 1), plan[4].DueMonth);
            // Tahmin: iade edilen alışverişin kalan 4 taksiti yok, süren plan duruyor.
            var upcoming = plan.Where(i => !i.IsCancelled && i.DueMonth > new DateOnly(2026, 10, 1)).ToList();
            Assert.All(upcoming, i => Assert.Equal(rows["M1"].Id, i.CardTransactionId));
            Assert.Equal(2, upcoming.Count);

            // Eylül neti: iki taksit − iade = 0. Taksitte her dönemin taksiti kendi ayında.
            var byMonth = await ExpensesByMonthAsync(u.UserId);
            Assert.Equal(0m, byMonth["2026-09"]);
            Assert.Equal(1000m, byMonth["2026-10"]);

            // Kullanıcı ilk taksitin kategorisini değiştirir (K6): bağlı satırlar izler.
            var t1 = rows["T1"];
            (t1.CategoryId, t1.CategorySource, t1.CategoryConfidence) = (CategoryCatalog.IdOf("ev-yasam"), CategorySource.User, 1m);
            await db.SaveChangesAsync();
        }
        await RunAsync(u.UserId);
        await using var check = factory.CreateDbContext();
        var linked = await check.CardTransactions.Where(m => m.CardId == u.Card && (m.IslemNo == "T2" || m.IslemNo == "R1"))
            .Select(m => m.CategoryId).ToListAsync();
        Assert.All(linked, c => Assert.Equal(CategoryCatalog.IdOf("ev-yasam"), c));
    }
}
