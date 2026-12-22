using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using FinCopilot.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RuleCategorizerTests(ApiFactory factory)
{
    private static readonly DateTimeOffset T = new(2026, 11, 16, 10, 0, 0, TimeSpan.FromHours(3));

    private sealed record Seeded(Guid UserId, Guid Account1, Guid Account2, Guid Card);

    private async Task<Seeded> SeedUserAsync()
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = ApiFactory.TestBankCode, RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        Account Acc(string r) => new()
        {
            Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, HspRef = r,
            ParaBirimi = "TRY", HspShb = "MEHMET KAYA",
        };
        var a1 = Acc("H1");
        var a2 = Acc("H2");
        var card = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = ApiFactory.TestBankCode, KartRef = "K1", KartTipi = "K" };

        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, a1, a2, card);
        await db.SaveChangesAsync();
        return new(user.Id, a1.Id, a2.Id, card.Id);
    }

    private static Transaction Tx(Guid account, string isl, string dir, decimal amount, string? islTur, string desc,
        string? counterparty = null, string? islAmc = null, int seconds = 0) => new()
    {
        Id = Guid.NewGuid(), AccountId = account, IslNo = isl, Amount = amount, Currency = "TRY", Direction = dir,
        IslTur = islTur, IslAmc = islAmc, DescriptionRaw = desc, CounterpartyName = counterparty, OccurredAt = T.AddSeconds(seconds),
    };

    private static CardTransaction CardTx(Guid card, string no, string dir, string merchant) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = no, Amount = 100m, Currency = "TRY", Direction = dir,
        DescriptionRaw = merchant, OccurredAt = T,
    };

    private async Task<RuleCategorizationResult> RunAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RuleCategorizer>().CategorizeAsync(userId, CancellationToken.None);
    }

    [Fact]
    public async Task Mcc_stage_decides_unknown_merchants_and_writes_the_reason()
    {
        var u = await SeedUserAsync();
        var byMcc = CardTx(u.Card, "M1", "B", "ZQX DUKKAN");
        byMcc.Mcc = "5812";
        var viaFacilitator = CardTx(u.Card, "M2", "B", "IYZICO * ZQX BUTIK");
        viaFacilitator.Mcc = "5651";
        var conflict = CardTx(u.Card, "M3", "B", "MIGROS 4521 KADIKOY TR");
        conflict.Mcc = "5812";
        var broad = CardTx(u.Card, "M4", "B", "ZQX PAZAR");
        broad.Mcc = "5999";
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(byMcc, viaFacilitator, conflict, broad);
            await db.SaveChangesAsync();
            Assert.Equal(MccCatalog.All.Count, await db.MccCategories.CountAsync()); // seed DB'de
        }

        await RunAsync(u.UserId);

        await using var check = factory.CreateDbContext();
        var rows = await check.CardTransactions.Where(t => t.CardId == u.Card).ToDictionaryAsync(t => t.IslemNo);
        Assert.Equal((CategoryCatalog.IdOf("yeme-icme"), CategorySource.Fusion, 0.90m, "MCC 5812", false),
            (rows["M1"].CategoryId, rows["M1"].CategorySource, rows["M1"].CategoryConfidence, rows["M1"].CategoryReason, rows["M1"].CategoryLowConfidence));
        // Ödeme kuruluşu üzerinden MCC tek başına baraj altı: Kategorisiz, nedeni yazılır (D12).
        Assert.Null(rows["M2"].CategoryId);
        Assert.StartsWith("baraj altı: en iyi aday giyim 0,50", rows["M2"].CategoryReason);
        Assert.Equal((CategoryCatalog.IdOf("market"), CategorySource.Fusion, 0.85m, true),
            (rows["M3"].CategoryId, rows["M3"].CategorySource, rows["M3"].CategoryConfidence, rows["M3"].CategoryLowConfidence));
        Assert.Null(rows["M4"].CategoryId); // geniş kod: modele kalır
    }

    [Fact]
    public async Task Applies_rules_and_leaves_the_rest_for_ml()
    {
        var u = await SeedUserAsync();
        var salary = Tx(u.Account1, "1", "A", 85_000m, "EFT", "EFT - DORUK YAZILIM - MAAS ODEMESI", "DORUK YAZILIM TEKNOLOJI AS", "05");
        // Açıklamada "HESAPLARIM ARASI" yok; iki bacak 5 sn arayla eşleşir.
        var outLeg = Tx(u.Account1, "2", "B", 20_000m, "FAST", "FAST GIDEN - birikim", "X");
        var inLeg = Tx(u.Account2, "3", "A", 20_000m, "FAST", "FAST - birikim", "X", seconds: 5);
        var bill = Tx(u.Account1, "4", "B", 1_100m, "KURUM_FATURA_ODEMESI", "CK BOGAZICI ELEKTRIK ELEKTRIK FATURASI", "CK BOGAZICI ELEKTRIK");
        var rent = Tx(u.Account1, "5", "B", 22_000m, "FAST", "FAST GIDEN - SELIN AKSOY - kira", "SELIN AKSOY");
        var shop = CardTx(u.Card, "C1", "B", "MIGROS 4521 KADIKOY TR");
        var market = CardTx(u.Card, "C2", "B", "TRENDYOL.COM");
        var corrected = CardTx(u.Card, "C3", "B", "STARBUCKS ALSANCAK 3329");
        corrected.CategoryId = CategoryCatalog.IdOf("eglence");
        corrected.CategorySource = CategorySource.User;
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(salary, outLeg, inLeg, bill, rent);
            db.AddRange(shop, market, corrected);
            await db.SaveChangesAsync();
        }

        var result = await RunAsync(u.UserId);

        Assert.Equal((6, 1), (result.Categorized, result.Remaining));
        await using (var db = factory.CreateDbContext())
        {
            async Task Expect(Guid id, string? slug, string? source)
            {
                var t = await db.Transactions.SingleAsync(x => x.Id == id);
                Assert.Equal(slug is null ? null : CategoryCatalog.IdOf(slug), t.CategoryId);
                Assert.Equal(source, t.CategorySource);
            }
            await Expect(salary.Id, "maas", CategorySource.IslAmc);
            await Expect(outLeg.Id, "kendi-hesaplari-arasi", CategorySource.Rule);
            await Expect(inLeg.Id, "kendi-hesaplari-arasi", CategorySource.Rule);
            await Expect(bill.Id, "elektrik", CategorySource.IslTur);
            await Expect(rent.Id, "kira", CategorySource.Fusion); // kişiye transfer, açıklamada amaç sözcüğü

            var cards = await db.CardTransactions.Where(t => t.CardId == u.Card).ToDictionaryAsync(t => t.IslemNo);
            Assert.Equal(CategoryCatalog.IdOf("market"), cards["C1"].CategoryId);
            Assert.Equal((CategorySource.Fusion, 0.85m, "liste: MIGROS"), (cards["C1"].CategorySource, cards["C1"].CategoryConfidence, cards["C1"].CategoryReason));
            Assert.Equal(MerchantCatalog.StableId("merchant", "MIGROS"), cards["C1"].MerchantId);
            Assert.Null(cards["C2"].CategoryId);
            Assert.Equal(MerchantCatalog.StableId("merchant", "TRENDYOL"), cards["C2"].MerchantId);
            // Kullanıcı düzeltmesi ezilmez.
            Assert.Equal(CategoryCatalog.IdOf("eglence"), cards["C3"].CategoryId);
            Assert.Equal(CategorySource.User, cards["C3"].CategorySource);
        }
    }

    [Fact]
    public async Task User_rule_applies_to_new_transactions_and_rerun_is_stable()
    {
        var u = await SeedUserAsync();
        var rent = Tx(u.Account1, "1", "B", 22_000m, "FAST", "FAST GIDEN - SELIN AKSOY - kira", "SELIN AKSOY");
        var ruleId = Guid.NewGuid();
        await using (var db = factory.CreateDbContext())
        {
            db.Add(rent);
            db.Add(new UserCategoryRule
            {
                Id = ruleId, UserId = u.UserId, MatchKey = "cp:SELIN AKSOY:B", CategoryId = CategoryCatalog.IdOf("kira"),
                CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(new RuleCategorizationResult(1, 0), await RunAsync(u.UserId));
        Assert.Equal(new RuleCategorizationResult(0, 0), await RunAsync(u.UserId)); // idempotent

        await using (var db = factory.CreateDbContext())
        {
            var t = await db.Transactions.SingleAsync(x => x.Id == rent.Id);
            Assert.Equal(CategoryCatalog.IdOf("kira"), t.CategoryId);
            Assert.Equal(CategorySource.User, t.CategorySource);
            Assert.Equal(ruleId, t.CategoryRuleId); // kural silinince bu satır yeniden kategorize edilir
        }
    }

    [Fact]
    public async Task Other_users_transactions_are_untouched()
    {
        var me = await SeedUserAsync();
        var other = await SeedUserAsync();
        var theirs = CardTx(other.Card, "C1", "B", "MIGROS 4521 KADIKOY TR");
        await using (var db = factory.CreateDbContext())
        {
            db.Add(theirs);
            await db.SaveChangesAsync();
        }

        await RunAsync(me.UserId);

        await using (var db = factory.CreateDbContext())
            Assert.Null((await db.CardTransactions.SingleAsync(t => t.Id == theirs.Id)).CategoryId);
    }
}
