using FinCopilot.Application.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>KK ödemesi adaylığı (İP4-3d-10, karar 20.12.2026). Adlar uydurma.</summary>
public class CardPaymentRulesTests
{
    private static readonly PaymentCard Marmara = new(Guid.NewGuid(), CardPaymentRules.BankWords("Marmara Bank"), "1029");
    private static readonly IReadOnlySet<string> Own = new HashSet<string> { "MEHMET KAYA" };

    private static bool May(string? islTur, string? desc, string? party) =>
        CardPaymentRules.AccountMayPay(islTur, desc, party, Marmara, Own);

    [Fact]
    public void Cc_payment_type_is_always_a_candidate() =>
        Assert.True(May("KK_ODEMESI", "KREDI KARTI ODEMESI BONUS ****9999", null));

    [Theory]
    [InlineData("FAST - MARMARA BANK A.S.", "MARMARA BANK A.S.")]
    [InlineData("EFT", "MARMARA BANKASI AŞ")]
    public void Transfer_to_the_cards_bank_is_a_candidate(string desc, string party) => Assert.True(May("FAST", desc, party));

    [Theory]
    [InlineData("FAST - KREDİ KARTI BORCU", null)]
    [InlineData("EFT - KART ODEMESI", "")]
    [InlineData("HAVALE - 5412********1029", null)]
    [InlineData("FAST - KK ODEME", "MEHMET KAYA")] // kendi adı: kendi kartına ödeme
    public void Transfer_with_card_words_or_last4_is_a_candidate(string desc, string? party) => Assert.True(May("FAST", desc, party));

    [Theory]
    [InlineData("FAST - AYSE DEMIR - kira", "AYSE DEMIR")]
    [InlineData("FAST - AYSE DEMIR - KREDI KARTI", "AYSE DEMIR")] // kişiye para: kart sözcüğü olsa da aday değil
    [InlineData("FAST - ANADOLU BANK A.S.", "ANADOLU BANK A.S.")] // başka bankanın adı
    [InlineData("HAVALE - 5412********10290", null)] // son 4 hane daha uzun bir sayının parçası
    [InlineData("EFT - TEKNOLOJI LTD STI", "TEKNOLOJI LTD STI")]
    [InlineData("FAST - MEHMET KAYA - HESAPLARIM ARASI", "MEHMET KAYA")] // kendi adına, kart sözcüğü/son 4 yok
    [InlineData("FAST", "MEHMET KAYA")]
    public void Other_transfers_are_not_candidates(string desc, string? party) => Assert.False(May("FAST", desc, party));

    [Theory]
    [InlineData("KURUM_FATURA_ODEMESI")]
    [InlineData("UYE_ISYERI_ISLEMLERI")]
    [InlineData(null)]
    public void Other_types_are_not_candidates(string? islTur) => Assert.False(May(islTur, "KREDI KARTI ODEMESI", null));

    [Theory]
    [InlineData("A", null, "ODEMENIZ ICIN TESEKKUR EDERIZ", true)]
    [InlineData("A", null, "HESAPTAN AKTARIM", true)]
    [InlineData("A", "5651", "LC WAIKIKI", false)] // iade: MCC'li
    [InlineData("A", null, "IADE - LC WAIKIKI", false)]
    [InlineData("B", null, "ODEME", false)]
    public void Card_side_candidates(string direction, string? mcc, string desc, bool expected) =>
        Assert.Equal(expected, CardPaymentRules.CardRowMayBePayment(direction, mcc, desc));

    [Theory]
    [InlineData("**** **** **** 1029", "1029")]
    [InlineData("1029", "1029")]
    [InlineData("10", null)]
    [InlineData(null, null)]
    public void Last4_from_masked_number(string? sonNo, string? expected) => Assert.Equal(expected, CardPaymentRules.Last4(sonNo));

    [Fact]
    public void Pairing_across_banks_with_a_pair_condition()
    {
        var t = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(3));
        var account = new DebitLeg(Guid.NewGuid(), "9001", 5000m, "TRY", t);
        var card = new DebitLeg(Guid.NewGuid(), "", 5000m, "TRY", t.AddDays(2));
        Assert.Single(DebitCardPairing.Pair([account], [card], 2, sameBank: false));
        Assert.Empty(DebitCardPairing.Pair([account], [card], 2)); // banka farklı
        Assert.Empty(DebitCardPairing.Pair([account], [card], 1, sameBank: false)); // pencere dışı
        Assert.Empty(DebitCardPairing.Pair([account], [card], 2, sameBank: false, allowed: (_, _) => false));
    }

    [Fact]
    public void Two_candidate_payments_do_not_match()
    {
        var t = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.FromHours(3));
        var a1 = new DebitLeg(Guid.NewGuid(), "9001", 5000m, "TRY", t);
        var a2 = new DebitLeg(Guid.NewGuid(), "9002", 5000m, "TRY", t);
        var card = new DebitLeg(Guid.NewGuid(), "", 5000m, "TRY", t.AddHours(5));
        Assert.Empty(DebitCardPairing.Pair([a1, a2], [card], 2, sameBank: false));
    }
}

/// <summary>İade ↔ orijinal alışveriş (İP4-3d-10).</summary>
public class RefundPairingTests
{
    private static readonly DateTimeOffset T = new(2026, 11, 10, 15, 0, 0, TimeSpan.FromHours(3));
    private static readonly Guid Card = Guid.NewGuid();

    private static RefundLeg Leg(string merchant, decimal amount, DateTimeOffset at, Guid? card = null, decimal refunded = 0,
        string currency = "TRY") =>
        new(Guid.NewGuid(), card ?? Card, RefundPairing.Key(merchant), amount, currency, at, refunded);

    private static IReadOnlyList<(Guid, Guid)> Pair(RefundLeg[] refunds, RefundLeg[] purchases) =>
        RefundPairing.Pair(refunds, purchases, 90);

    [Fact]
    public void Full_refund_matches_the_purchase()
    {
        var p = Leg("LC WAIKIKI FORUM", 2400m, T);
        var r = Leg("LC WAIKIKI FORUM", 2400m, T.AddDays(4));
        Assert.Equal([(r.Id, p.Id)], Pair([r], [p]));
    }

    [Fact]
    public void Refund_words_are_ignored_in_the_name() =>
        Assert.Equal(RefundPairing.Key("LC WAIKIKI FORUM"), RefundPairing.Key("İADE - LC WAIKIKI FORUM"));

    [Fact]
    public void Two_partial_refunds_cannot_exceed_the_purchase()
    {
        var p = Leg("BOYNER", 1000m, T);
        var r1 = Leg("BOYNER", 600m, T.AddDays(2));
        var r2 = Leg("BOYNER", 400m, T.AddDays(5));
        var r3 = Leg("BOYNER", 1m, T.AddDays(6));
        Assert.Equal([(r1.Id, p.Id), (r2.Id, p.Id)], Pair([r3, r2, r1], [p]));
    }

    [Fact]
    public void Earlier_refunds_reduce_what_is_left() =>
        Assert.Empty(Pair([Leg("BOYNER", 500m, T.AddDays(3))], [Leg("BOYNER", 1000m, T, refunded: 600m)]));

    [Theory]
    [InlineData(90, true)]
    [InlineData(91, false)]
    [InlineData(-1, false)] // iade alışverişten önce olamaz
    public void Window_is_90_days_back(int days, bool matches)
    {
        var p = Leg("BOYNER", 1000m, T);
        var r = Leg("BOYNER", 1000m, T.AddDays(days));
        Assert.Equal(matches, Pair([r], [p]).Count == 1);
    }

    [Fact]
    public void Other_merchant_card_or_currency_does_not_match()
    {
        var r = Leg("BOYNER", 100m, T.AddDays(1));
        Assert.Empty(Pair([r], [Leg("ZARA", 100m, T)]));
        Assert.Empty(Pair([r], [Leg("BOYNER", 100m, T, card: Guid.NewGuid())]));
        Assert.Empty(Pair([r], [Leg("BOYNER", 100m, T, currency: "USD")]));
        Assert.Empty(Pair([r], [Leg("BOYNER", 99m, T)])); // iade orijinalden büyük
    }

    [Fact]
    public void Nearest_earlier_purchase_wins_and_a_tie_does_not_match()
    {
        var older = Leg("STARBUCKS", 150m, T);
        var newer = Leg("STARBUCKS", 150m, T.AddDays(3));
        var r = Leg("STARBUCKS", 150m, T.AddDays(5));
        Assert.Equal([(r.Id, newer.Id)], Pair([r], [older, newer]));

        var twin = Leg("STARBUCKS", 150m, T.AddDays(3));
        Assert.Empty(Pair([r], [newer, twin with { Id = Guid.NewGuid() }]));
    }
}

/// <summary>Taksit grupları ve türetilen plan (İP4-3d-10).</summary>
public class InstallmentGroupingTests
{
    private static readonly Guid Card = Guid.NewGuid();

    private static InstallmentLine Line(int period, DateTimeOffset at, decimal amount = 1000m, int count = 6, decimal total = 6000m,
        string merchant = "MEDIAMARKT") =>
        new(Guid.NewGuid(), Card, merchant, count, total, period, amount, at);

    private static DateTimeOffset M(int month, int day = 21) => new(2026, month, day, 0, 5, 0, TimeSpan.FromHours(3));

    [Fact]
    public void Lines_of_one_purchase_form_a_group_with_the_first_as_parent()
    {
        var l1 = Line(1, M(3, 9));
        var l2 = Line(2, M(3));
        var l3 = Line(3, M(4));
        var g = Assert.Single(InstallmentGrouping.Group([l3, l1, l2]));
        Assert.Equal(l1.Id, g.Parent.Id);
        Assert.Equal([l1.Id, l2.Id, l3.Id], g.Lines.Select(l => l.Id));
    }

    [Fact]
    public void Two_identical_purchases_are_ambiguous()
    {
        Assert.Empty(InstallmentGrouping.Group([Line(1, M(3)), Line(1, M(5)), Line(2, M(6))]));
        Assert.Equal(2, InstallmentGrouping.Group([Line(1, M(3)), Line(1, M(5), merchant: "VATAN")]).Count);
    }

    [Fact]
    public void Plan_uses_seen_lines_and_counts_months_from_the_last_one()
    {
        var g = InstallmentGrouping.Group([Line(1, M(3, 9), 1000.01m, total: 6000m), Line(2, M(3, 21))])[0];
        var plan = InstallmentGrouping.Plan(g);
        Assert.Equal([1, 2, 3, 4, 5, 6], plan.Select(p => p.No));
        Assert.Equal(new DateOnly(2026, 3, 1), plan[0].DueMonth);
        Assert.Equal(new DateOnly(2026, 3, 1), plan[1].DueMonth);
        Assert.Equal(new DateOnly(2026, 7, 1), plan[5].DueMonth);
        Assert.Equal(1000.01m, plan[2].Amount);
        Assert.Equal(6000m - 1000.01m * 5, plan[5].Amount); // son taksit kalan
    }

    [Fact]
    public void Plan_without_the_first_line_counts_back()
    {
        var g = InstallmentGrouping.Group([Line(4, M(6)), Line(5, M(7))])[0];
        var plan = InstallmentGrouping.Plan(g);
        Assert.Equal(new DateOnly(2026, 3, 1), plan[0].DueMonth);
        Assert.Equal(new DateOnly(2026, 8, 1), plan[5].DueMonth);
    }
}
