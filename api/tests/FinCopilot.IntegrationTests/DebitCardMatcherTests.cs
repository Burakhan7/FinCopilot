using FinCopilot.Application.BankData;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>2b eşleştirmesi ve banka metni ayrıştırıcı (İP4-3d-9) gerçek DB ile.</summary>
[Collection(ApiCollection.Name)]
public class DebitCardMatcherTests(ApiFactory factory)
{
    private static readonly DateTimeOffset T = new(2026, 11, 16, 14, 0, 0, TimeSpan.FromHours(3));

    private sealed record Seeded(Guid UserId, Guid Account, Guid DebitCard, Guid CreditCard);

    private async Task<Seeded> SeedAsync()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = ApiFactory.TestBankCode, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        var account = new Account
        {
            Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = "H1",
            ParaBirimi = "TRY", HspShb = "MEHMET KAYA",
        };
        Card C(string r, string type) => new() { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = r, KartTipi = type };
        var debit = C("B1", "B");
        var credit = C("K1", "K");
        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, account, debit, credit);
        await db.SaveChangesAsync();
        return new(user.Id, account.Id, debit.Id, credit.Id);
    }

    private static string Pos(string merchant, int no = 123456) =>
        $"POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : {merchant} MUTABAKAT : {no}";

    private static Transaction Acc(Guid account, string isl, decimal amount, DateTimeOffset at, string desc, string islTur = "UYE_ISYERI_ISLEMLERI") => new()
    {
        Id = Guid.NewGuid(), AccountId = account, IslNo = isl, Amount = amount, Currency = "TRY", Direction = "B",
        IslTur = islTur, DescriptionRaw = desc, OccurredAt = at,
    };

    private static CardTransaction Card(Guid card, string no, decimal amount, DateTimeOffset at, string merchant, string? mcc) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = no, Amount = amount, Currency = "TRY", Direction = "B",
        DescriptionRaw = merchant, Mcc = mcc, OccurredAt = at, DonemDegeri = 0,
    };

    private async Task<DebitMatchResult> MatchAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<DebitCardMatcher>().MatchAsync(userId, CancellationToken.None);
    }

    private async Task CategorizeAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RuleCategorizer>().CategorizeAsync(userId, CancellationToken.None);
    }

    private async Task<decimal> SpendingAsync(Guid userId)
    {
        await using var db = factory.CreateDbContext();
        return await SpendingScope.AccountRows(db, userId).Where(t => t.Direction == "B").SumAsync(t => t.Amount)
               + await SpendingScope.CardRows(db, userId).Where(m => m.Direction == "B").SumAsync(m => m.Amount);
    }

    [Fact]
    public async Task Matches_enriches_parses_and_keeps_totals()
    {
        var u = await SeedAsync();
        var matched = Acc(u.Account, "1", 412.30m, T, Pos("ZQX KASAP 12"));
        var cardMatched = Card(u.DebitCard, "D1", 412.30m, T.AddDays(-1), "ZQX KASAP 12", "5411");
        var old = Acc(u.Account, "2", 99.90m, T.AddMonths(-5), Pos("MIGROS 4521 KADIKOY")); // 0/-1'den eski: 09 yok
        var plain = Acc(u.Account, "3", 50m, T, "ZQX DUKKAN"); // kalıpsız banka metni
        var tieA = Acc(u.Account, "4", 75m, T.AddHours(-2), Pos("ZQX A"));
        var tieB = Acc(u.Account, "5", 75m, T.AddHours(2), Pos("ZQX B"));
        var cardTie = Card(u.DebitCard, "D2", 75m, T, "ZQX AB", "5812");
        var farCard = Card(u.DebitCard, "D3", 50m, T.AddDays(2), "ZQX DUKKAN", "5651"); // +2 gün: eşleşmez
        var transfer = Acc(u.Account, "6", 1000m, T, "FAST GIDEN - X - borc", "FAST"); // banka kartı harcaması değil
        var credit = Card(u.CreditCard, "C1", 412.30m, T, "ZQX KASAP 12", "5411"); // kredi kartı: 2b'ye girmez
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(matched, cardMatched, old, plain, tieA, tieB, cardTie, farCard, transfer, credit);
            await db.SaveChangesAsync();
        }
        var before = await SpendingAsync(u.UserId);

        var result = await MatchAsync(u.UserId);

        Assert.Equal(new DebitMatchResult(1, 3, 1), result); // old + tieA + tieB ayrıştırıldı, plain kaldı
        Assert.Equal(before, await SpendingAsync(u.UserId)); // çift sayım yok: 09 satırları toplamda hiç yok
        Assert.Equal(412.30m + 99.90m + 50m + 75m + 75m + 1000m + 412.30m, before);

        await using (var check = factory.CreateDbContext())
        {
            var tx = await check.Transactions.Where(t => t.AccountId == u.Account).ToDictionaryAsync(t => t.IslNo);
            Assert.Equal(("5411", "ZQX KASAP 12", TransactionMatchSource.Card09), (tx["1"].Mcc, tx["1"].MerchantNameClean, tx["1"].MatchSource));
            Assert.Equal((null, "MIGROS 4521 KADIKOY", TransactionMatchSource.Parser), (tx["2"].Mcc, tx["2"].MerchantNameClean, tx["2"].MatchSource));
            Assert.Equal(("ZQX A", TransactionMatchSource.Parser), (tx["4"].MerchantNameClean, tx["4"].MatchSource)); // eşitlik: eşleşmedi
            Assert.Null(tx["3"].MatchSource);
            Assert.Null(tx["6"].MatchSource);
            var cards = await check.CardTransactions.Where(m => m.CardId == u.DebitCard || m.CardId == u.CreditCard).ToDictionaryAsync(m => m.IslemNo);
            Assert.Equal(matched.Id, cards["D1"].MatchedTransactionId);
            Assert.Null(cards["D2"].MatchedTransactionId);
            Assert.Null(cards["D3"].MatchedTransactionId);
            Assert.Null(cards["C1"].MatchedTransactionId);
        }

        // Kategorizasyon zenginleştirilmiş girdiyi kullanır: 09'un MCC'si ve ayrıştırılan işyeri adı.
        await CategorizeAsync(u.UserId);
        await using (var check = factory.CreateDbContext())
        {
            var tx = await check.Transactions.Where(t => t.AccountId == u.Account).ToDictionaryAsync(t => t.IslNo);
            Assert.Equal((CategoryCatalog.IdOf("market"), "MCC 5411"), (tx["1"].CategoryId, tx["1"].CategoryReason));
            Assert.Equal((CategoryCatalog.IdOf("market"), "liste: MIGROS"), (tx["2"].CategoryId, tx["2"].CategoryReason));
            var debitRows = await check.CardTransactions.Where(m => m.CardId == u.DebitCard).ToListAsync();
            Assert.All(debitRows, m => Assert.Null(m.CategoryId)); // 09 satırı ayrı harcama değil
        }

        // İkinci çalıştırma bir şey değiştirmez (idempotent).
        Assert.Equal(new DebitMatchResult(0, 3, 1), await MatchAsync(u.UserId));
        Assert.Equal(before, await SpendingAsync(u.UserId));
    }

    [Fact]
    public async Task Late_card_row_upgrades_a_parsed_row_and_keeps_the_users_category()
    {
        var u = await SeedAsync();
        var parsed = Acc(u.Account, "1", 230m, T, Pos("ZQX BUTIK"));
        var userChosen = Acc(u.Account, "2", 640m, T, Pos("ZQX MOBILYA"));
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(parsed, userChosen);
            await db.SaveChangesAsync();
        }
        await MatchAsync(u.UserId);
        await CategorizeAsync(u.UserId);
        await using (var db = factory.CreateDbContext())
        {
            var t = await db.Transactions.SingleAsync(x => x.Id == userChosen.Id);
            (t.CategoryId, t.CategorySource, t.CategoryConfidence) = (CategoryCatalog.IdOf("ev-yasam"), CategorySource.User, 1m);
            // 09 satırları bir sonraki senkronda geldi.
            db.AddRange(Card(u.DebitCard, "D1", 230m, T, "ZQX BUTIK", "5651"), Card(u.DebitCard, "D2", 640m, T, "ZQX MOBILYA", "5712"));
            await db.SaveChangesAsync();
        }

        Assert.Equal(new DebitMatchResult(2, 0, 0), await MatchAsync(u.UserId));
        await CategorizeAsync(u.UserId);

        await using var check = factory.CreateDbContext();
        var rows = await check.Transactions.Where(t => t.AccountId == u.Account).ToDictionaryAsync(t => t.IslNo);
        Assert.Equal((TransactionMatchSource.Card09, "5651", CategoryCatalog.IdOf("giyim"), "MCC 5651"),
            (rows["1"].MatchSource, rows["1"].Mcc, rows["1"].CategoryId, rows["1"].CategoryReason));
        Assert.Equal((TransactionMatchSource.Card09, "5712", CategoryCatalog.IdOf("ev-yasam"), CategorySource.User),
            (rows["2"].MatchSource, rows["2"].Mcc, rows["2"].CategoryId, rows["2"].CategorySource)); // kullanıcının seçimi korunur
    }
}
