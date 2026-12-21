using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;
using static FinCopilot.Application.Enrichment.MovementType;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>İP4-3d-8: hareket tipi. Her tip için en az 3 olumlu, 1 olumsuz örnek.</summary>
public class MovementTypeTests
{
    private static readonly CategorizationContext Ctx = new()
    {
        Merchants = MerchantMatcherTests.Seed,
        OwnNames = new HashSet<string> { "MEHMET KAYA" },
    };

    private static MovementType CardType(string direction, string description, string? mcc = null, int installments = 1) =>
        MovementTypeClassifier.Classify(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "card", Direction = direction, Description = DescriptionNormalizer.Normalize(description),
            RawDescription = description, Mcc = mcc, InstallmentCount = installments,
        }, Ctx);

    private static MovementType AccountType(string direction, string? islTur, string description, string? counterparty = null, string? islAmc = null) =>
        MovementTypeClassifier.Classify(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "account", Direction = direction, IslTur = islTur, IslAmc = islAmc,
            Description = DescriptionNormalizer.Normalize(description), RawDescription = description,
            Counterparty = DescriptionNormalizer.Normalize(counterparty),
        }, Ctx);

    // ---------------------------------------------------------------- kart

    [Theory]
    [InlineData("MIGROS KADIKOY", "5411")]
    [InlineData("ZQX DUKKAN", null)]
    [InlineData("SHELL KADIKOY", "5541")]
    public void Card_purchase(string d, string? mcc) => Assert.Equal(CardPurchase, CardType("B", d, mcc));

    [Theory]
    [InlineData("MIGROS KADIKOY", "5411")]
    [InlineData("ZARA ISTINYE", "5651")]
    [InlineData("ZQX IADE", null)]
    public void Card_refund(string d, string? mcc) => Assert.Equal(CardRefund, CardType("A", d, mcc));

    [Theory]
    [InlineData("ODEMENIZ ICIN TESEKKUR EDERIZ")]
    [InlineData("HESAPTAN ODEME")]
    [InlineData("KREDI KARTI ODEMESI")]
    public void Card_payment(string d) => Assert.Equal(CardPayment, CardType("A", d));

    [Theory]
    [InlineData("VATAN BILGISAYAR", "5732", 6)]
    [InlineData("ZARA ISTINYE", "5651", 3)]
    [InlineData("ZQX MOBILYA", null, 12)]
    public void Installment(string d, string? mcc, int n) => Assert.Equal(MovementType.Installment, CardType("B", d, mcc, n));

    [Theory]
    [InlineData("AKDI/GECIKME FAIZI")]
    [InlineData("BSMV")]
    [InlineData("KART YILLIK UYELIK UCRETI")]
    [InlineData("AKDI/GECIKME ***ZI")] // maskeli (ilk 3 harf; Mock biçimi)
    [InlineData("NAKIT AVANS ********")] // maskeli (tamamı, KOMISYON)
    public void Card_bank_fee(string d) => Assert.Equal(BankFee, CardType("B", d));

    [Theory]
    [InlineData("ATM NAKIT AVANS", "6011")]
    [InlineData("BANKA SUBESI NAKIT", "6010")]
    [InlineData("ZQX", "6011")]
    public void Card_cash(string d, string mcc) => Assert.Equal(Atm, CardType("B", d, mcc));

    [Fact]
    public void Card_negatives()
    {
        Assert.NotEqual(CardPayment, CardType("A", "MIGROS KADIKOY", "5411")); // alacak ama ödeme sözcüğü yok
        Assert.NotEqual(BankFee, CardType("B", "FAIZSIZ TAKSIT MAGAZASI", "5651")); // MCC'li işyeri masraf değil
        Assert.NotEqual(BankFee, CardType("B", "*** INDIRIM")); // maske uzunluğu hassas kelimeye uymuyor
        Assert.NotEqual(Atm, CardType("B", "ATM CAFE", "5812"));
        Assert.NotEqual(MovementType.Installment, CardType("B", "ZARA", "5651", 1));
    }

    // ---------------------------------------------------------------- hesap

    [Theory]
    [InlineData("FAST", "FAST - HESAPLARIM ARASI", "BASKA BIRI")]
    [InlineData("EFT", "EFT - birikim", "Mehmet Kaya")]
    [InlineData("HAVALE", "HAVALE - HESAPLARIM ARASI", null)]
    public void Transfer_own(string islTur, string d, string? cp) => Assert.Equal(TransferOwn, AccountType("B", islTur, d, cp));

    [Theory]
    [InlineData("FAST", "FAST GIDEN - SELIN AKSOY - kira", "SELIN AKSOY")]
    [InlineData("EFT", "EFT - HATICE YILMAZ - harclik", "HATICE YILMAZ")]
    [InlineData("HAVALE", "HAVALE - ALI VELI", "ALI VELI")]
    public void Transfer_person(string islTur, string d, string cp) => Assert.Equal(TransferPerson, AccountType("B", islTur, d, cp));

    [Theory]
    [InlineData("EFT", "EFT GIDEN - CAMLIK SITESI YONETIMI", "CAMLIK SITESI YONETIMI")]
    [InlineData("EFT", "EFT GIDEN - Deniz Ticaret A.Ş.", "Deniz Ticaret A.Ş.")]
    [InlineData("FAST", "FAST - KADIKOY VERGI DAIRESI", "KADIKOY VERGI DAIRESI")]
    public void Transfer_org(string islTur, string d, string cp) => Assert.Equal(TransferOrg, AccountType("B", islTur, d, cp));

    [Theory]
    [InlineData("KURUM_FATURA_ODEMESI", "GEDIZ ELEKTRIK FATURASI")]
    [InlineData("KURUM_FATURA_ODEMESI", "IGDAS DOGALGAZ")]
    [InlineData("KURUM_FATURA_ODEMESI", "TURKCELL FATURA")]
    public void Bill(string islTur, string d) => Assert.Equal(MovementType.Bill, AccountType("B", islTur, d));

    [Theory]
    [InlineData("EFT", "EFT - DORUK YAZILIM - MAAS", "DORUK YAZILIM AS")]
    [InlineData("HAVALE", "MAAS ODEMESI", null)]
    [InlineData("DIGER", "MAAS", null)]
    public void Salary(string islTur, string d, string? cp) => Assert.Equal(MovementType.Salary, AccountType("A", islTur, d, cp, "05"));

    [Theory]
    [InlineData("KK_ODEMESI", "KREDI KARTI ODEMESI GOLD ****3307")]
    [InlineData("KK_ODEMESI", "KART BORCU")]
    [InlineData("KK_ODEMESI", "OTOMATIK ODEME")]
    public void Cc_payment(string islTur, string d) => Assert.Equal(CcPayment, AccountType("B", islTur, d));

    [Theory]
    [InlineData("UCRET_KOMISYON_FAIZ", "KMH FAIZ TAHAKKUKU")]
    [InlineData("UCRET_KOMISYON_FAIZ", "HESAP ISLETIM UCRETI")]
    [InlineData("UCRET_KOMISYON_FAIZ", "EFT UCRETI")]
    public void Account_bank_fee(string islTur, string d) => Assert.Equal(BankFee, AccountType("B", islTur, d));

    // Transferin masrafı transferin türüyle ve karşı tarafsız gelir (teşhis setinde 12 satır, kişi transferi sanılıyordu).
    [Theory]
    [InlineData("HAVALE", "4821HQKB00012345 REFERANSLI HAVALE KOMİSYONU TAHSİLATI")]
    [InlineData("HAVALE", "4821HQKB00012345 REFERANSLI HAVALE - BSMV TAHSİLATI")]
    [InlineData("EFT", "EFT ÜCRETİ TAHSİLATI")]
    [InlineData("FAST", "FAST *******N TAHSILATI")]
    [InlineData(null, "HESAP MASRAFI")]
    public void Transfer_fee_line_without_counterparty(string? islTur, string d) => Assert.Equal(BankFee, AccountType("B", islTur, d));

    [Fact]
    public void Fee_words_do_not_turn_person_transfers_into_fees()
    {
        Assert.Equal(TransferPerson, AccountType("B", "HAVALE", "HAVALE - AYSE DEMIR - KOMISYON PAYI", "AYSE DEMIR")); // karşı taraf var
        Assert.Equal(TransferPerson, AccountType("B", "FAST", "OKUL UCRETI")); // ücret, tahsilat yok
        Assert.NotEqual(BankFee, AccountType("A", "HAVALE", "REFERANSLI HAVALE KOMISYONU IADESI")); // alacak
        // Hesapta tam maske kart numarasıdır (KK ödemesi), maskeli "faiz" sayılmaz.
        Assert.NotEqual(BankFee, AccountType("B", null, "KREDI KARTI 5400 **** **** 1234 BORC TAHSILAT"));
        Assert.NotEqual(BankFee, AccountType("B", null, "KART **** TAHSILAT"));
    }

    [Theory]
    [InlineData("PARA_CEKME", "B", "ATM PARA CEKME")]
    [InlineData("PARA_CEKME", "B", "SUBEDEN NAKIT")]
    [InlineData("PARA_YATIRMA", "A", "ATM PARA YATIRMA")]
    public void Account_atm(string islTur, string dir, string d) => Assert.Equal(Atm, AccountType(dir, islTur, d));

    [Theory]
    [InlineData("STARBUCKS ALSANCAK 3329")]
    [InlineData("POS SATIS MIGROS")]
    [InlineData("ZQX")]
    public void Debit_purchase(string d) => Assert.Equal(DebitPurchase, AccountType("B", "UYE_ISYERI_ISLEMLERI", d));

    [Theory]
    [InlineData("DIGER", "ZQX")]
    [InlineData("SGK_ODEMESI", "SGK PRIM")]
    [InlineData(null, "ACIKLAMA")]
    public void Other(string? islTur, string d) => Assert.Equal(MovementType.Other, AccountType("B", islTur, d));

    [Fact]
    public void Account_negatives()
    {
        Assert.NotEqual(TransferOwn, AccountType("B", "KK_ODEMESI", "KREDI KARTI ODEMESI", "MEHMET KAYA")); // transfer türü değil
        Assert.NotEqual(MovementType.Salary, AccountType("B", "EFT", "MAAS", "X", "05")); // maaş ödemek
        Assert.NotEqual(TransferPerson, AccountType("B", "EFT", "EFT - Deniz A.Ş.", "Deniz A.Ş."));
        Assert.NotEqual(MovementType.Bill, AccountType("B", "EFT", "ELEKTRIK FATURASI", "ALI VELI"));
        Assert.NotEqual(DebitPurchase, AccountType("B", "EFT", "STARBUCKS", "STARBUCKS"));
    }

    [Fact]
    public void Type_names_follow_the_plan_table()
    {
        Assert.Equal(14, Enum.GetValues<MovementType>().Length);
        Assert.Equal(14, Enum.GetValues<MovementType>().Select(MovementTypeClassifier.Name).Distinct().Count());
        Assert.Equal("debit_purchase", MovementTypeClassifier.Name(DebitPurchase));
    }
}

/// <summary>İP4-3d-8: tek çözücü (formül onaylı 17.12.2026, D5 skorları, geçici baraj 0,60).</summary>
public class EvidenceResolverTests
{
    private static readonly EnrichmentOptions O = new();
    private static int Id(string slug) => CategoryCatalog.IdOf(slug);

    private static Evidence List(string slug) => new(EvidenceKind.MerchantList, Id(slug), 0.85m, CategorySource.Alias, $"liste: {slug}");
    private static Evidence Mcc(string slug, decimal score = 0.90m) => new(EvidenceKind.Mcc, Id(slug), score, CategorySource.Mcc, "MCC x");
    private static Evidence Model(string slug, decimal p) => new(EvidenceKind.Model, Id(slug), p * 0.8m, CategorySource.Ml, $"model {p}");
    private static Evidence Precise(string slug, string source = CategorySource.IslAmc) => new(EvidenceKind.Precise, Id(slug), 0.95m, source, "kesin");

    [Fact]
    public void Precise_source_wins_without_fusion()
    {
        var r = EvidenceResolver.Resolve([Precise("kira"), List("market"), Mcc("market")], O);
        Assert.Equal((Id("kira"), CategorySource.IslAmc, 0.95m, false), (r.CategoryId, r.Source, r.Confidence, r.LowConfidence));
    }

    [Fact]
    public void User_rule_beats_everything()
    {
        var user = new Evidence(EvidenceKind.Precise, Id("ev-yasam"), 1m, CategorySource.User, "kullanıcı kuralı");
        var r = EvidenceResolver.Resolve([user, Precise("market"), List("market"), Mcc("market")], O);
        Assert.Equal((Id("ev-yasam"), CategorySource.User, 1m), (r.CategoryId, r.Source, r.Confidence));
    }

    [Fact]
    public void Agreement_raises_the_score()
    {
        var r = EvidenceResolver.Resolve([List("market"), Mcc("market")], O);
        Assert.Equal((Id("market"), CategorySource.Fusion, 0.985m, false), (r.CategoryId, r.Source, r.Confidence, r.LowConfidence));
        Assert.Equal("liste: market + MCC x", r.Reason);
    }

    [Fact]
    public void Parent_mcc_supports_the_child_category()
    {
        var r = EvidenceResolver.Resolve([List("elektrik"), Mcc("fatura")], O); // 4900 → fatura, liste → elektrik
        Assert.Equal((Id("elektrik"), 0.985m, false), (r.CategoryId, r.Confidence, r.LowConfidence));
    }

    [Fact]
    public void Conflict_list_wins_with_low_confidence()
    {
        var r = EvidenceResolver.Resolve([List("market"), Mcc("yeme-icme")], O);
        Assert.Equal((Id("market"), 0.85m, true), (r.CategoryId, r.Confidence, r.LowConfidence));
        Assert.Contains("liste kazandı", r.Reason);
    }

    [Fact]
    public void Name_group_takes_the_highest_not_the_product()
    {
        // Liste ve model aynı addan beslenir: 0,85 ile 0,72 birleşmez, en yüksek alınır.
        var r = EvidenceResolver.Resolve([List("market"), Model("market", 0.9m)], O);
        Assert.Equal(0.85m, r.Confidence);
    }

    [Fact]
    public void Model_contributes_only_its_top_prediction()
    {
        var r = EvidenceResolver.Resolve([Model("giyim", 0.9m), Model("market", 0.85m)], O);
        Assert.Equal((Id("giyim"), 0.72m), (r.CategoryId, r.Confidence));
    }

    [Fact]
    public void Ambiguous_candidates_stay_uncategorized()
    {
        // Model 0,95 × 0,8 = 0,76 (giyim) – MCC 0,90 (market): fark 0,14 < 0,15.
        var r = EvidenceResolver.Resolve([Model("giyim", 0.95m), Mcc("market")], O);
        Assert.Null(r.CategoryId);
        Assert.StartsWith("belirsiz: market 0,90 / giyim 0,76", r.Reason);
    }

    [Fact]
    public void Below_threshold_stays_uncategorized_with_a_reason()
    {
        var r = EvidenceResolver.Resolve([Mcc("giyim", 0.50m)], O);
        Assert.Null(r.CategoryId);
        Assert.Equal("baraj altı: en iyi aday giyim 0,50 (MCC x)", r.Reason);

        var lower = new EnrichmentOptions { FusionThreshold = 0.45m };
        Assert.Equal(Id("giyim"), EvidenceResolver.Resolve([Mcc("giyim", 0.50m)], lower).CategoryId);
        Assert.True(EvidenceResolver.Resolve([Mcc("giyim", 0.50m)], lower).LowConfidence); // < 0,60
    }

    [Fact]
    public void No_evidence_no_decision()
    {
        var r = EvidenceResolver.Resolve([], O);
        Assert.Equal(new Resolution(null, null, null, false, null), r);
    }
}
