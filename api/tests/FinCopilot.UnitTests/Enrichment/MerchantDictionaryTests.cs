using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>İP4-3d-9b: işyeri anahtarı, Jaro-Winkler, sözlük araması ve MCC yayılımı. Adlar uydurma (ZQX…).</summary>
public class MerchantDictionaryTests
{
    [Theory]
    [InlineData("ZQX KAFE KADIKOY", "ZQX KAFE")]
    [InlineData("ZQX KAFE BESIKTAS", "ZQX KAFE")]
    [InlineData("ZQX KAFE 4521", "ZQX KAFE")]
    [InlineData("ZQX KAFE 4521 KADIKOY TR", "ZQX KAFE")]
    [InlineData("zqx kafe kadıköy", "ZQX KAFE")]
    [InlineData("ZQX KAFE İSTANBUL", "ZQX KAFE")]
    [InlineData("ZQX KAFE  -  ANKARA", "ZQX KAFE")]
    [InlineData("ZQX ÇİÇEKÇİ ŞİŞLİ", "ZQX CICEKCI")]
    [InlineData("ZQX GIDA 12.30 TR", "ZQX GIDA")]
    [InlineData("ZQX GIDA TUR", "ZQX GIDA")]
    [InlineData("MIGROS 4521 KADIKOY", "MIGROS")]
    [InlineData("MIGROS 0012 BORNOVA", "MIGROS")]
    [InlineData("İSTANBUL KAFE", "ISTANBUL KAFE")] // ilk sözcük il adı olsa da silinmez
    [InlineData("4521 ZQX", "4521 ZQX")] // ilk sözcük korunur
    [InlineData("ZQX*KAFE 0099", "ZQX * KAFE")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Key_drops_branch_district_number_and_country(string? name, string expected) =>
        Assert.Equal(expected, MerchantKey.Of(name));

    [Fact]
    public void Same_merchant_in_two_districts_has_one_key() =>
        Assert.Equal(MerchantKey.Of("ZQX KASAP 12 KADIKOY"), MerchantKey.Of("ZQX KASAP 7 BESIKTAS"));

    [Theory]
    [InlineData("MARTHA", "MARHTA", 0.961)]
    [InlineData("DWAYNE", "DUANE", 0.84)]
    [InlineData("ABC", "ABC", 1.0)]
    [InlineData("ABC", "XYZ", 0.0)]
    public void Jaro_winkler_known_values(string a, string b, double expected) =>
        Assert.Equal(expected, JaroWinkler.Similarity(a, b), 2);

    private static MerchantDictionary Dict(params (string Key, string Mcc, bool Conflict)[] entries) => new(entries);

    [Fact]
    public void Exact_key_hits()
    {
        var hit = Dict(("ZQX KASAP", "5411", false)).Lookup("ZQX KASAP");
        Assert.Equal(new DictionaryHit("ZQX KASAP", "5411", true, 1), hit);
    }

    [Fact]
    public void Fuzzy_needs_the_same_first_token_and_high_similarity()
    {
        var d = Dict(("ZQX KASAPCI", "5411", false));
        var hit = d.Lookup("ZQX KASAPCII");
        Assert.NotNull(hit);
        Assert.False(hit.Exact);
        Assert.True(hit.Similarity >= 0.92);
        Assert.Null(d.Lookup("ZQY KASAPCI")); // ilk sözcük farklı
        Assert.Null(d.Lookup("ZQX MOBILYA")); // benzerlik eşik altı
    }

    [Fact]
    public void Conflicting_keys_are_not_used()
    {
        var d = Dict(("ZQX KAFE", "5814", true));
        Assert.Null(d.Lookup("ZQX KAFE"));
        Assert.Null(d.Lookup("ZQX KAFEE"));
    }

    [Fact]
    public void Equally_similar_keys_with_different_mcc_give_no_hit()
    {
        var d = Dict(("ZQX ABCD", "5411", false), ("ZQX ABCE", "5814", false));
        Assert.Null(d.Lookup("ZQX ABCF"));
    }

    [Fact]
    public void Observing_another_mcc_marks_conflict_and_counts_users_once()
    {
        var e = new MerchantMccEntry { MerchantKey = "ZQX KAFE", CleanName = "ZQX KAFE", Mcc = "5814" };
        MerchantDictionaryRules.Observe(e, "5814", 3, true, DateTimeOffset.UnixEpoch);
        MerchantDictionaryRules.Observe(e, "5814", 2, false, DateTimeOffset.UnixEpoch);
        Assert.Equal((5, 1, false), (e.SeenCount, e.DistinctUsers, e.Conflict));
        MerchantDictionaryRules.Observe(e, "5411", 1, true, DateTimeOffset.UnixEpoch);
        Assert.Equal((6, 2, true), (e.SeenCount, e.DistinctUsers, e.Conflict));
    }

    // ---------------------------------------------------------------- yayılım kanıtı

    private static readonly Dictionary<string, MccCategory> Mccs = MccCatalog.All.ToDictionary(m => m.Mcc);

    private static CategoryDecision Debit(string merchant, MerchantDictionary dict, string? mcc = null, string direction = "B") =>
        CategoryRules.Decide(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "account", Direction = direction, IslTur = "UYE_ISYERI_ISLEMLERI", IslAmc = "99",
            Description = MerchantKey.Of(merchant), Mcc = mcc,
        }, new CategorizationContext { Merchants = MerchantMatcherTests.Seed, Mccs = Mccs, MerchantDictionary = dict });

    [Fact]
    public void Exact_spread_is_an_independent_mcc_evidence()
    {
        var d = Debit("ZQX KASAP 12 BESIKTAS", Dict(("ZQX KASAP", "5411", false)));
        Assert.Equal((CategoryCatalog.IdOf("market"), CategorySource.Fusion, 0.90m, "MCC yayılımı (tam) 5411"),
            (d.CategoryId, d.Source, d.Confidence, d.Reason));
    }

    [Fact]
    public void Fuzzy_spread_alone_stays_below_the_threshold_and_shows_in_the_reason()
    {
        var d = Debit("ZQX KASAPCII", Dict(("ZQX KASAPCI", "5411", false)));
        Assert.Null(d.CategoryId); // 0,55 < baraj 0,60: Kategorisiz, sonraki senkronda yeniden denenir
        Assert.Equal("baraj altı: en iyi aday market 0,55 (bulanık eşleşme: ZQX KASAPCI → 5411 (0,55))", d.Reason);
    }

    [Fact]
    public void Fuzzy_spread_does_not_add_to_the_model_in_the_same_category()
    {
        // Ad grubunda kategori başına en yüksek: model 0,72 kazanır, bulanık 0,55 eklenmez.
        var d = CategoryRules.Decide(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "account", Direction = "B", IslTur = "UYE_ISYERI_ISLEMLERI", IslAmc = "99",
            Description = "ZQX KASAPCII", ModelCategoryId = CategoryCatalog.IdOf("market"), ModelProbability = 0.90m,
        }, new CategorizationContext { Merchants = MerchantMatcherTests.Seed, Mccs = Mccs, MerchantDictionary = Dict(("ZQX KASAPCI", "5411", false)) });
        Assert.Equal((CategoryCatalog.IdOf("market"), 0.72m), (d.CategoryId, d.Confidence));
    }

    [Fact]
    public void Spread_agrees_with_the_list_and_combines()
    {
        var d = Debit("MIGROS 4521 KADIKOY", Dict(("MIGROS", "5411", false)));
        Assert.Equal(1 - (1 - 0.85m) * (1 - 0.90m), d.Confidence);
    }

    [Fact]
    public void No_spread_when_the_bank_gave_an_mcc_a_refund_or_a_broad_code()
    {
        var dict = Dict(("ZQX KASAP", "5411", false), ("ZQX PAZAR", "5999", false));
        Assert.Equal("MCC 5812", Debit("ZQX KASAP", dict, mcc: "5812").Reason); // 09'un MCC'si kazanır
        Assert.NotEqual(CategoryCatalog.IdOf("market"), Debit("ZQX KASAP", dict, direction: "A").CategoryId);
        Assert.Null(Debit("ZQX PAZAR", dict).CategoryId); // geniş kod kanıt değil
    }
}
