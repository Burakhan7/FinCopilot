using FinCopilot.Application.BankData;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Consents;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinCopilot.IntegrationTests;

/// <summary>İşyeri sözlüğü ve eski banka kartı harcamalarına MCC yayılımı (İP4-3d-9b) gerçek DB ile.</summary>
[Collection(ApiCollection.Name)]
public class MerchantDictionaryTests(ApiFactory factory)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 14, 0, 0, TimeSpan.FromHours(3));

    /// <summary>Sözlük global: testler birbirinin anahtarını görmesin diye her test kendi önekini kullanır.</summary>
    private static string Prefix() => "ZQ" + Random.Shared.Next(100_000, 999_999);

    private sealed record Seeded(Guid UserId, Guid Account, Guid Debit);

    private async Task<Seeded> SeedAsync(string holder)
    {
        var user = new User { Id = Guid.NewGuid(), Phone = "5" + Random.Shared.NextInt64(100_000_000, 999_999_999), CreatedAt = DateTimeOffset.UtcNow };
        var consent = new Consent
        {
            Id = Guid.NewGuid(), UserId = user.Id, HhsKod = "9003", RizaDrm = RizaDurumu.YetkiKullanildi,
            IzinTurleri = ["01"], CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        var account = new Account { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = "9003", HspRef = "H1", ParaBirimi = "TRY", HspShb = holder };
        var debit = new Card { Id = Guid.NewGuid(), UserId = user.Id, ConsentId = consent.Id, HhsKod = "9003", KartRef = "B1", KartTipi = "B" };
        await using var db = factory.CreateDbContext();
        db.AddRange(user, consent, account, debit);
        await db.SaveChangesAsync();
        return new(user.Id, account.Id, debit.Id);
    }

    private static string Pos(string merchant) => $"POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : {merchant} MUTABAKAT : 123456";

    private static Transaction Acc(Guid account, decimal amount, DateTimeOffset at, string merchant) => new()
    {
        Id = Guid.NewGuid(), AccountId = account, IslNo = Guid.NewGuid().ToString("N")[..12], Amount = amount, Currency = "TRY",
        Direction = "B", IslTur = "UYE_ISYERI_ISLEMLERI", IslAmc = "99", DescriptionRaw = Pos(merchant), OccurredAt = at,
    };

    private static CardTransaction Card09(Guid card, decimal amount, DateTimeOffset at, string merchant, string mcc) => new()
    {
        Id = Guid.NewGuid(), CardId = card, IslemNo = Guid.NewGuid().ToString("N")[..12], Amount = amount, Currency = "TRY",
        Direction = "B", DescriptionRaw = merchant, Mcc = mcc, OccurredAt = at, DonemDegeri = 0,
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

    private async Task<Transaction> TxAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Transactions.AsNoTracking().SingleAsync(t => t.Id == id);
    }

    [Fact]
    public async Task Learned_mapping_categorizes_old_rows_and_is_shared_without_personal_data()
    {
        var p = Prefix();
        var a = await SeedAsync("AYSE DEMIR");
        var b = await SeedAsync("CAN YILMAZ");
        var bOld = Acc(b.Account, 310m, Now.AddMonths(-6), $"{p} KASAP 3 USKUDAR");
        await AddAsync(bOld);
        await RunAsync(b.UserId);
        Assert.Null((await TxAsync(bOld.Id)).CategoryId); // sözlükte yok, kanıt yok

        // A'nın son ayında 2b eşleşmesi: banka metni + 09 (temiz ad, MCC) → sözlük öğrenir.
        var aRecent = Acc(a.Account, 412.30m, Now, $"{p} KASAP 12 KADIKOY");
        var aOld = Acc(a.Account, 99m, Now.AddMonths(-5), $"{p} KASAP 7 BESIKTAS");
        await AddAsync(aRecent, aOld, Card09(a.Debit, 412.30m, Now, $"{p} KASAP 12", "5411"));
        decimal before;
        await using (var db = factory.CreateDbContext())
            before = await SpendingScope.Expenses(db, a.UserId).SumAsync(e => e.Amount);

        var result = await RunAsync(a.UserId);

        Assert.Equal(new DictionaryLearnResult(1, 1, 0), result.Dictionary);
        var market = CategoryCatalog.IdOf("market");
        var old = await TxAsync(aOld.Id);
        Assert.Equal((market, CategorySource.Fusion, "MCC yayılımı (tam) 5411"), (old.CategoryId, old.CategorySource, old.CategoryReason));
        await using (var db = factory.CreateDbContext())
        {
            Assert.Equal(before, await SpendingScope.Expenses(db, a.UserId).SumAsync(e => e.Amount)); // yalnız kategori değişti
            var entry = await db.MerchantMccDictionary.SingleAsync(e => e.MerchantKey == $"{p} KASAP");
            Assert.Equal(($"{p} KASAP 12", "5411", 1, 1, false), (entry.CleanName, entry.Mcc, entry.SeenCount, entry.DistinctUsers, entry.Conflict));
            // Sözlükte kullanıcıya dair alan yok (D11).
            Assert.DoesNotContain(typeof(MerchantMccEntry).GetProperties(), pr => pr.PropertyType == typeof(Guid) && pr.Name != "Id");
            Assert.DoesNotContain(await db.MerchantMccDictionary.Select(e => e.CleanName).ToListAsync(), n => n.Contains("AYSE") || n.Contains("CAN"));
        }

        // Başka kullanıcının eski ayı da yararlanır; B kendi eşleşmesini öğretince kullanıcı sayısı 2 olur.
        await RunAsync(b.UserId);
        Assert.Equal(market, (await TxAsync(bOld.Id)).CategoryId);
        await AddAsync(Acc(b.Account, 55m, Now, $"{p} KASAP 3 USKUDAR"), Card09(b.Debit, 55m, Now, $"{p} KASAP 3", "5411"));
        await RunAsync(b.UserId);
        await RunAsync(b.UserId); // aynı satır iki kez öğretilmez
        await using (var db = factory.CreateDbContext())
        {
            var entry = await db.MerchantMccDictionary.SingleAsync(e => e.MerchantKey == $"{p} KASAP");
            Assert.Equal((2, 2), (entry.SeenCount, entry.DistinctUsers));
        }
    }

    [Fact]
    public async Task Conflicting_mcc_stops_spreading()
    {
        var p = Prefix();
        var a = await SeedAsync("AYSE DEMIR");
        var b = await SeedAsync("CAN YILMAZ");
        await AddAsync(Acc(a.Account, 80m, Now, $"{p} DUKKAN 1 KONAK"), Card09(a.Debit, 80m, Now, $"{p} DUKKAN", "5411"));
        await RunAsync(a.UserId);
        var old = Acc(b.Account, 40m, Now.AddMonths(-4), $"{p} DUKKAN 9 BORNOVA");
        await AddAsync(old, Acc(b.Account, 90m, Now, $"{p} DUKKAN 2 KONAK"), Card09(b.Debit, 90m, Now, $"{p} DUKKAN", "5814"));

        var result = await RunAsync(b.UserId);

        Assert.Equal(1, result.Dictionary.Conflicts);
        Assert.Null((await TxAsync(old.Id)).CategoryId);
        await using var db = factory.CreateDbContext();
        Assert.True((await db.MerchantMccDictionary.SingleAsync(e => e.MerchantKey == $"{p} DUKKAN")).Conflict);
    }

    [Fact]
    public async Task Fusion_rows_change_only_when_the_score_rises()
    {
        var p = Prefix();
        var a = await SeedAsync("AYSE DEMIR");
        var low = Acc(a.Account, 120m, Now.AddMonths(-5), $"{p} BUTIK 4 KONAK");
        var high = Acc(a.Account, 130m, Now.AddMonths(-5), $"{p} MOBILYA 4 KONAK");
        // Önceki çalıştırmanın sonucu: ayrıştırılmış ad + fusion kararı; biri düşük, biri yüksek güvenli.
        (low.MatchSource, low.MerchantNameClean) = (TransactionMatchSource.Parser, $"{p} BUTIK 4 KONAK");
        (high.MatchSource, high.MerchantNameClean) = (TransactionMatchSource.Parser, $"{p} MOBILYA 4 KONAK");
        (low.CategoryId, low.CategorySource, low.CategoryConfidence) = (CategoryCatalog.IdOf("diger"), CategorySource.Fusion, 0.62m);
        (high.CategoryId, high.CategorySource, high.CategoryConfidence) = (CategoryCatalog.IdOf("ev-yasam"), CategorySource.Fusion, 0.99m);
        await AddAsync(low, high,
            Acc(a.Account, 200m, Now, $"{p} BUTIK 1 KONAK"), Card09(a.Debit, 200m, Now, $"{p} BUTIK", "5651"),
            Acc(a.Account, 300m, Now, $"{p} MOBILYA 1 KONAK"), Card09(a.Debit, 300m, Now, $"{p} MOBILYA", "5651"));

        await RunAsync(a.UserId);

        var giyim = CategoryCatalog.IdOf("giyim");
        Assert.Equal((giyim, 0.90m), ((await TxAsync(low.Id)).CategoryId, (await TxAsync(low.Id)).CategoryConfidence));
        Assert.Equal(CategoryCatalog.IdOf("ev-yasam"), (await TxAsync(high.Id)).CategoryId); // 0,90 < 0,99: korunur
    }
}
