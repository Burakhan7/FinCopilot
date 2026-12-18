using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>İP4-3d-7: MCC tablosu ve MCC kural aşaması.</summary>
public class MccTests
{
    private const string Unknown = "ZQX DUKKAN";
    private static readonly Dictionary<string, MccCategory> Table = MccCatalog.All.ToDictionary(m => m.Mcc);
    private static readonly EnrichmentOptions Options = new();
    private static readonly EvidenceScores S = Options.Scores;

    private static CategorizationContext Context(IReadOnlySet<string>? facilitators = null) => new()
    {
        Merchants = MerchantMatcherTests.Seed,
        Mccs = Table,
        Options = Options,
        PaymentFacilitators = facilitators ?? new EnrichmentOptions().EffectivePaymentFacilitators,
    };

    private static CategoryDecision Card(string description, string? mcc, string direction = "B", CategorizationContext? ctx = null) =>
        CategoryRules.Decide(new CategorizationInput
        {
            Id = Guid.NewGuid(), Kind = "card", Direction = direction,
            Description = DescriptionNormalizer.Normalize(description), Mcc = mcc,
        }, ctx ?? Context());

    // ---------------------------------------------------------------- seed

    [Fact]
    public void Seed_is_unique_and_counts_are_fixed()
    {
        Assert.Equal(MccCatalog.All.Count, Table.Count); // kod tekil
        Assert.All(MccCatalog.All, m => Assert.Matches("^[0-9]{4}$", m.Mcc));
        Assert.All(MccCatalog.All, m => Assert.Contains(CategoryCatalog.All, c => c.Id == m.CategoryId));
        Assert.All(MccCatalog.All, m => Assert.False(string.IsNullOrWhiteSpace(m.Source)));
        // 593 ön provizyon + 370 kesin (300 hava yolu kodu dahil) + 22 geniş
        Assert.Equal(593, MccCatalog.Preauth.Count);
        Assert.Equal(22, MccCatalog.Broad.Count);
        Assert.Equal(593 + MccCatalog.Precise.Count + 22, MccCatalog.All.Count);
        Assert.Equal(300 + 70, MccCatalog.Precise.Count);
    }

    [Theory]
    [InlineData("5999")] [InlineData("5399")] [InlineData("5311")] [InlineData("5310")] [InlineData("7399")]
    [InlineData("7299")] [InlineData("5815")] [InlineData("5816")] [InlineData("5817")] [InlineData("5818")]
    [InlineData("4829")] [InlineData("6012")] [InlineData("6051")] [InlineData("5813")] [InlineData("7999")]
    public void Broad_codes_are_hints_only(string mcc)
    {
        Assert.False(Table[mcc].IsPrecise);
        var d = Card(Unknown, mcc);
        Assert.False(d.IsDecided); // geniş kod karar vermez
    }

    [Fact]
    public void Preauth_codes_are_kept()
    {
        foreach (var code in new[] { "5542", "7011", "3501", "3999", "7512", "3351", "3441" })
            Assert.True(Table[code] is { IsPreauth: true, IsPrecise: true }, code);
        Assert.Equal(593, MccCatalog.All.Count(m => m.IsPreauth));
        Assert.DoesNotContain(MccCatalog.Precise.Concat(MccCatalog.Broad), m => m.IsPreauth);
    }

    // ---------------------------------------------------------------- MCC aşaması

    [Theory]
    [InlineData("5411", "market")]
    [InlineData("5812", "yeme-icme")]
    [InlineData("5541", "akaryakit")]
    [InlineData("5542", "akaryakit")]
    [InlineData("4121", "ulasim")]
    [InlineData("4511", "ulasim")]
    [InlineData("3005", "ulasim")]
    [InlineData("4722", "seyahat")]
    [InlineData("7011", "seyahat")]
    [InlineData("5651", "giyim")]
    [InlineData("5732", "elektronik")]
    [InlineData("5912", "saglik-kozmetik")]
    [InlineData("7832", "eglence")]
    [InlineData("5712", "ev-yasam")]
    [InlineData("4899", "abonelik")]
    [InlineData("4814", "telefon-internet")]
    [InlineData("4900", "fatura")]
    [InlineData("8220", "egitim")]
    [InlineData("9311", "vergi-sgk")]
    [InlineData("6011", "nakit-cekim")]
    public void Precise_code_decides_when_merchant_is_unknown(string mcc, string slug)
    {
        var d = Card(Unknown, mcc);

        var expectedSource = mcc is "6010" or "6011" ? CategorySource.Rule : CategorySource.Fusion; // nakit çekim: hareket tipi
        Assert.Equal((CategoryCatalog.IdOf(slug), expectedSource), (d.CategoryId, d.Source));
        Assert.False(d.LowConfidence);
        if (expectedSource == CategorySource.Fusion) Assert.Equal((S.Mcc, $"MCC {mcc}"), (d.Confidence, d.Reason));
    }

    [Fact]
    public void Every_precise_category_has_a_positive_case()
    {
        foreach (var group in MccCatalog.Precise.Concat(MccCatalog.Preauth).GroupBy(m => m.CategoryId))
        {
            var d = Card(Unknown, group.First().Mcc);
            Assert.Equal(group.Key, d.CategoryId);
        }
    }

    [Fact]
    public void Mcc_only_decides_spending()
    {
        // Alacakta MCC işyerinin türüdür, hareketin değil: kart alacağı iade (tip), market değil.
        var refund = Card(Unknown, "5411", "A");
        Assert.Equal((CategoryCatalog.IdOf("iade"), MovementType.CardRefund), (refund.CategoryId, refund.Type));
        Assert.False(Card(Unknown, "5411", "N").IsDecided);
    }

    [Fact]
    public void Unknown_code_or_no_code_leaves_it_to_the_model()
    {
        Assert.False(Card(Unknown, "0001").IsDecided);
        Assert.False(Card(Unknown, null).IsDecided);
    }

    [Fact]
    public void List_wins_over_conflicting_mcc_with_low_confidence()
    {
        var d = Card("MIGROS KADIKOY", "5812");

        // Liste kazanır, skoru listenin (0,85), ama lowConfidence (MCC ödeme kuruluşunun olabilir).
        Assert.Equal((CategoryCatalog.IdOf("market"), CategorySource.Fusion, S.MerchantList), (d.CategoryId, d.Source, d.Confidence));
        Assert.True(d.LowConfidence);
        Assert.Equal("liste: MIGROS; liste kazandı, MCC 5812 (yeme-icme) ile çelişiyor", d.Reason);
    }

    [Fact]
    public void List_and_matching_mcc_keep_full_confidence()
    {
        var d = Card("MIGROS KADIKOY", "5411");

        // 1 − (1 − 0,85)(1 − 0,90) = 0,985
        Assert.Equal((CategoryCatalog.IdOf("market"), CategorySource.Fusion, 0.985m), (d.CategoryId, d.Source, d.Confidence));
        Assert.Equal("liste: MIGROS + MCC 5411", d.Reason);
        Assert.Equal("liste: MIGROS", Card("MIGROS KADIKOY", "5999").Reason); // geniş kod: kanıt sayılmaz
    }

    [Theory]
    [InlineData("IYZICO * ZQX DUKKAN", "IYZICO")]
    [InlineData("IYZICO*ZQX DUKKAN", "IYZICO")]
    [InlineData("PAYTR ZQX DUKKAN", "PAYTR")]
    [InlineData("PAPARA ZQX DUKKAN", "PAPARA")]
    public void Payment_facilitator_lowers_the_mcc_score(string description, string facilitator)
    {
        // Tek başına 0,50: geçici baraj (0,60) altında → Kategorisiz, nedeni yazılır (D12).
        var d = Card(description, "5651");

        Assert.False(d.IsDecided);
        Assert.Equal($"baraj altı: en iyi aday giyim 0,50 (MCC 5651 (ödeme kuruluşu {facilitator} üzerinden))", d.Reason);
    }

    [Fact]
    public void Facilitator_list_comes_from_config()
    {
        var none = new EnrichmentOptions { PaymentFacilitators = [] }.EffectivePaymentFacilitators;
        Assert.Equal(S.Mcc, Card("IYZICO * ZQX DUKKAN", "5651", ctx: Context(none)).Confidence);

        var custom = new EnrichmentOptions { PaymentFacilitators = ["ödeal"] }.EffectivePaymentFacilitators;
        Assert.Equal(["ODEAL"], custom);
        Assert.False(Card("ODEAL ZQX DUKKAN", "5651", ctx: Context(custom)).IsDecided);
        Assert.Contains("PAPARA", new EnrichmentOptions().EffectivePaymentFacilitators);
    }

    [Fact]
    public void Facilitator_name_inside_a_word_is_not_a_match()
    {
        Assert.Null(CategoryRules.PaymentFacilitatorIn("PARAMOUNT SINEMA", Context()));
        Assert.Equal("PARAM", CategoryRules.PaymentFacilitatorIn("PARAM ZQX", Context()));
    }
}
