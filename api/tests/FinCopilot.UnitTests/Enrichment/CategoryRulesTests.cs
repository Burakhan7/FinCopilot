using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using FinCopilot.Infrastructure.Persistence.Seed;

namespace FinCopilot.UnitTests.Enrichment;

public class CategoryRulesTests
{
    private static readonly Guid Migros = MerchantCatalog.StableId("merchant", "MIGROS");

    private static CategorizationContext Context(
        IReadOnlyDictionary<string, int>? rules = null, IReadOnlySet<Guid>? paired = null) => new()
    {
        Merchants = MerchantMatcherTests.Seed,
        UserRules = rules ?? new Dictionary<string, int>(),
        OwnNames = new HashSet<string> { "MEHMET KAYA" },
        PairedOwnTransfers = paired ?? new HashSet<Guid>(),
    };

    private static CategorizationInput Account(string direction, string? islTur, string description,
        string? counterparty = null, string? islAmc = null, Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(), Kind = "account", Direction = direction, IslTur = islTur, IslAmc = islAmc,
        Description = DescriptionNormalizer.Normalize(description),
        Counterparty = DescriptionNormalizer.Normalize(counterparty),
    };

    private static CategorizationInput Card(string direction, string islTur, string merchant) => new()
    {
        Id = Guid.NewGuid(), Kind = "card", Direction = direction, IslTur = islTur,
        Description = DescriptionNormalizer.Normalize(merchant),
    };

    /// <summary>D5 skorları: kullanıcı kuralı 1,00, kesin kaynak 0,95, yalnız liste (fusion) 0,85.</summary>
    private static void AssertCategory(CategoryDecision d, string slug, string source)
    {
        Assert.Equal(CategoryCatalog.IdOf(slug), d.CategoryId);
        Assert.Equal(source, d.Source);
        Assert.Equal(source switch { CategorySource.User => 1.00m, CategorySource.Fusion => 0.85m, _ => 0.95m }, d.Confidence);
        Assert.False(d.LowConfidence);
        Assert.False(string.IsNullOrEmpty(d.Reason));
    }

    // 1. Kendi hesapları arası

    [Fact]
    public void Own_transfer_by_description()
    {
        AssertCategory(CategoryRules.Decide(Account("B", "FAST", "FAST - HESAPLARIM ARASI", "MEHMET KAYA"), Context()),
            "kendi-hesaplari-arasi", CategorySource.Rule);
        AssertCategory(CategoryRules.Decide(Account("A", "HAVALE", "HAVALE - HESAPLARIM ARASI", "BASKA BIRI"), Context()),
            "kendi-hesaplari-arasi", CategorySource.Rule);
    }

    [Fact]
    public void Own_transfer_by_own_name_as_counterparty()
    {
        AssertCategory(CategoryRules.Decide(Account("A", "EFT", "EFT - birikim", "Mehmet Kaya"), Context()),
            "kendi-hesaplari-arasi", CategorySource.Rule);
    }

    [Fact]
    public void Own_transfer_by_paired_leg()
    {
        var id = Guid.NewGuid();

        AssertCategory(CategoryRules.Decide(Account("B", "FAST", "FAST GIDEN - X - para", "X", id: id), Context(paired: new HashSet<Guid> { id })),
            "kendi-hesaplari-arasi", CategorySource.Rule);
    }

    [Fact]
    public void Own_transfer_needs_a_transfer_type()
    {
        // Kart ödemesi açıklamasında kullanıcının adı geçse de kendi hesapları arası değildir.
        var d = CategoryRules.Decide(Account("B", "KK_ODEMESI", "KREDI KARTI ODEMESI", "MEHMET KAYA"), Context());

        AssertCategory(d, "kredi-karti-odemesi", CategorySource.IslTur);
    }

    // 2. Kullanıcı kuralı

    [Fact]
    public void User_rule_by_merchant_beats_alias()
    {
        var rules = new Dictionary<string, int> { [CategoryRules.MerchantKey(Migros)] = CategoryCatalog.IdOf("ev-yasam") };

        var d = CategoryRules.Decide(Card("B", "ALISVERIS", "MIGROS 4521 KADIKOY TR"), Context(rules));

        AssertCategory(d, "ev-yasam", CategorySource.User);
        Assert.Equal(Migros, d.MerchantId);
    }

    [Fact]
    public void User_rule_by_counterparty_text()
    {
        var rules = new Dictionary<string, int> { ["SELIN AKSOY"] = CategoryCatalog.IdOf("kira") };

        AssertCategory(CategoryRules.Decide(Account("B", "FAST", "FAST GIDEN - SELIN AKSOY - kira", "SELIN AKSOY"), Context(rules)),
            "kira", CategorySource.User);
    }

    [Fact]
    public void User_rule_by_description_when_no_counterparty()
    {
        var rules = new Dictionary<string, int> { ["LOKANTA"] = CategoryCatalog.IdOf("yeme-icme") };

        AssertCategory(CategoryRules.Decide(Card("B", "ALISVERIS", "LOKANTA BORNOVA 8301"), Context(rules)),
            "yeme-icme", CategorySource.User);
    }

    [Fact]
    public void User_rule_of_other_key_does_not_apply()
    {
        var rules = new Dictionary<string, int> { ["SELIN AKSOY"] = CategoryCatalog.IdOf("kira") };

        Assert.False(CategoryRules.Decide(Card("B", "ALISVERIS", "LOKANTA BORNOVA 8301"), Context(rules)).IsDecided);
    }

    [Fact]
    public void Own_transfer_rule_comes_before_user_rule()
    {
        var rules = new Dictionary<string, int> { ["MEHMET KAYA"] = CategoryCatalog.IdOf("diger") };

        AssertCategory(CategoryRules.Decide(Account("B", "FAST", "FAST - HESAPLARIM ARASI", "MEHMET KAYA"), Context(rules)),
            "kendi-hesaplari-arasi", CategorySource.Rule);
    }

    // 3. islAmc

    [Theory]
    [InlineData("01", "B", "kira")]
    [InlineData("05", "A", "maas")]
    [InlineData("06", "A", "serbest-gelir")]
    [InlineData("10", "B", "egitim")]
    [InlineData("10", "A", "burs-harclik")]
    [InlineData("11", "B", "aidat")]
    [InlineData("16", "B", "vergi-sgk")]
    [InlineData("19", "B", "saglik-kozmetik")]
    public void IslAmc_maps_with_direction(string islAmc, string direction, string slug)
    {
        AssertCategory(CategoryRules.Decide(Account(direction, "EFT", "EFT - X - aciklama", "X", islAmc), Context()),
            slug, CategorySource.IslAmc);
    }

    [Theory]
    [InlineData("05", "B", "transfer-giden")] // maaş ödemek bireysel kullanıcıda anlamlı değil
    [InlineData("07", "A", "transfer-gelen")] // bireysel: harçlık da olabilir borç iadesi de
    [InlineData("04", "B", "transfer-giden")] // e-ticaret: ürüne göre değişir
    [InlineData(null, "B", "transfer-giden")]
    public void Broad_or_mismatched_islAmc_on_person_transfer_is_a_transfer(string? islAmc, string direction, string slug)
    {
        // D10: kişiye/kişiden para transferdir; kategori sorusu sorulmaz.
        AssertCategory(CategoryRules.Decide(Account(direction, "FAST", "FAST - X - y", "X", islAmc), Context()), slug, CategorySource.Rule);
    }

    [Theory]
    [InlineData("04", "B")]
    [InlineData(null, "B")]
    public void Broad_islAmc_on_other_types_is_left_open(string? islAmc, string direction)
    {
        Assert.False(CategoryRules.Decide(Account(direction, "DIGER", "ZQX ISLEM", null, islAmc), Context()).IsDecided);
    }

    // 4. islTur

    [Theory]
    [InlineData("SGK_ODEMESI", "SOSYAL GUVENLIK KURUMU BAG-KUR PRIM ODEMESI", "SOSYAL GUVENLIK KURUMU", "vergi-sgk")]
    [InlineData("VERGI_ODEMESI", "GELIR IDARESI GECICI VERGI", "GELIR IDARESI BASKANLIGI", "vergi-sgk")]
    [InlineData("UCRET_KOMISYON_FAIZ", "KMH FAIZ TAHAKKUKU", null, "banka-masrafi")]
    [InlineData("KK_ODEMESI", "KREDI KARTI ODEMESI GOLD KART ****3307", null, "kredi-karti-odemesi")]
    [InlineData("PARA_CEKME", "ATM PARA CEKME", null, "nakit-cekim")]
    [InlineData("KURUM_FATURA_ODEMESI", "GEDIZ ELEKTRIK ELEKTRIK FATURASI", "GEDIZ ELEKTRIK", "elektrik")]
    [InlineData("KURUM_FATURA_ODEMESI", "IGDAS DOGALGAZ FATURASI", "IGDAS", "dogalgaz")]
    [InlineData("KURUM_FATURA_ODEMESI", "BILINMEYEN BELEDIYE SU", "BILINMEYEN BELEDIYE", "fatura")]
    public void Account_islTur_maps(string islTur, string desc, string? counterparty, string slug)
    {
        AssertCategory(CategoryRules.Decide(Account("B", islTur, desc, counterparty), Context()), slug, CategorySource.IslTur);
    }

    [Fact]
    public void Account_islTur_does_not_apply_to_incoming()
    {
        // Gelen ücret iadesi banka masrafı değildir.
        Assert.False(CategoryRules.Decide(Account("A", "UCRET_KOMISYON_FAIZ", "UCRET IADESI"), Context()).IsDecided);
    }

    [Theory]
    [InlineData("FAIZ", "B", "AKDI/GECIKME FAIZI", "banka-masrafi")]
    [InlineData("VERGI", "B", "BSMV", "banka-masrafi")]
    [InlineData("UCRET", "B", "KART YILLIK UYELIK UCRETI", "banka-masrafi")]
    [InlineData("ODEME", "A", "ODEMENIZ ICIN TESEKKUR EDERIZ", "kredi-karti-odemesi")]
    [InlineData("ALISVERIS", "A", "MIGROS 4521 KADIKOY TR", "iade")]
    public void Card_type_maps_without_islemTuru(string islTur, string direction, string desc, string slug)
    {
        // Kartta islemTuru yok (ÖHVPS 09): tip yön, MCC ve açıklamadan bulunur; Mock'un iç türü yok sayılır.
        AssertCategory(CategoryRules.Decide(Card(direction, islTur, desc), Context()), slug, CategorySource.Rule);
        AssertCategory(CategoryRules.Decide(Card(direction, "BILINMEYEN", desc), Context()), slug, CategorySource.Rule);
    }

    // 5. İşyeri

    [Theory]
    [InlineData("ALISVERIS", "MIGROS 4521 KADIKOY TR", "market")]
    [InlineData("TAKSITLI_ALISVERIS", "VATAN BILGISAYAR KONAK", "elektronik")]
    [InlineData("YURTDISI_ALISVERIS", "UBER *TRIP", "ulasim")]
    [InlineData("ALISVERIS", "NETFLIX.COM", "abonelik")]
    public void Card_purchase_by_merchant(string islTur, string desc, string slug)
    {
        AssertCategory(CategoryRules.Decide(Card("B", islTur, desc), Context()), slug, CategorySource.Fusion);
    }

    [Fact]
    public void Debit_card_purchase_in_account_uses_description()
    {
        var d = CategoryRules.Decide(Account("B", "UYE_ISYERI_ISLEMLERI", "STARBUCKS ALSANCAK 3329"), Context());

        AssertCategory(d, "yeme-icme", CategorySource.Fusion);
    }

    [Fact]
    public void Marketplace_keeps_merchant_but_leaves_category_to_ml()
    {
        var d = CategoryRules.Decide(Card("B", "ALISVERIS", "TRENDYOL.COM"), Context());

        Assert.False(d.IsDecided);
        Assert.Equal(MerchantCatalog.StableId("merchant", "TRENDYOL"), d.MerchantId);
    }

    [Fact]
    public void Person_transfer_without_code_is_a_transfer()
    {
        var d = CategoryRules.Decide(Account("B", "FAST", "FAST GIDEN - SELIN AKSOY - kira", "SELIN AKSOY"), Context());

        AssertCategory(d, "transfer-giden", CategorySource.Rule); // D10; kullanıcı değiştirirse K6 kuralı
        Assert.Equal(MovementType.TransferPerson, d.Type);
        Assert.Null(d.MerchantId);
    }
}

public class OwnTransferDetectorTests
{
    private static readonly Guid A1 = Guid.NewGuid(), A2 = Guid.NewGuid();
    private static readonly DateTimeOffset T = new(2026, 11, 16, 10, 0, 0, TimeSpan.FromHours(3));

    private static TransferLeg Leg(Guid account, string dir, decimal amount, int seconds, string ccy = "TRY") =>
        new(Guid.NewGuid(), account, dir, amount, ccy, T.AddSeconds(seconds));

    [Fact]
    public void Pairs_outgoing_and_incoming_between_own_accounts()
    {
        var o = Leg(A1, "B", 20_000m, 0);
        var i = Leg(A2, "A", 20_000m, 5);

        Assert.Equal(new HashSet<Guid> { o.Id, i.Id }, OwnTransferDetector.Detect([o, i]));
    }

    [Fact]
    public void Does_not_pair_same_account_other_amount_currency_or_far_time()
    {
        var o = Leg(A1, "B", 20_000m, 0);

        Assert.Empty(OwnTransferDetector.Detect([o, Leg(A1, "A", 20_000m, 5)]));
        Assert.Empty(OwnTransferDetector.Detect([o, Leg(A2, "A", 19_999m, 5)]));
        Assert.Empty(OwnTransferDetector.Detect([o, Leg(A2, "A", 20_000m, 5, "USD")]));
        Assert.Empty(OwnTransferDetector.Detect([o, Leg(A2, "A", 20_000m, 61)]));
    }

    [Fact]
    public void Each_leg_is_paired_once_with_the_closest()
    {
        var o = Leg(A1, "B", 500m, 0);
        var far = Leg(A2, "A", 500m, 50);
        var near = Leg(A2, "A", 500m, 3);

        var paired = OwnTransferDetector.Detect([o, far, near]);

        Assert.Equal(new HashSet<Guid> { o.Id, near.Id }, paired);
    }
}
