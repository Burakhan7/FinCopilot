using System.Text.RegularExpressions;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Enrichment;

/// <summary>Banka metni ayrıştırıcı (İP4-3d-9). Örnekler teşhis setinin biçiminde, işyeri adları uydurma.</summary>
public class BankDescriptionParserTests
{
    [Theory]
    // pos-isyeri: teşhis setindeki biçim
    [InlineData("POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : MIGROS 4521 KADIKOY MUTABAKAT : 123456", "MIGROS 4521 KADIKOY", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : ECZANE DENIZ MUTABAKAT : 902211", "ECZANE DENIZ", false)]
    [InlineData("SANAL POS ALIŞVERİŞ (YURTİÇİ) KART NO : **** İŞYERİ : TRENDYOL.COM MUTABAKAT : 1", "TRENDYOL.COM", true)]
    [InlineData("SANAL POS ALIŞVERİŞ KART NO : **** İŞYERİ : IYZICO/ZQX BUTIK MUTABAKAT : 77", "IYZICO/ZQX BUTIK", true)]
    [InlineData("ZİRAAT SANAL POS ALIŞVERİŞ KART NO : **** İŞYERİ : GETIR MUTABAKAT : 5", "GETIR", true)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : A101 2231 34 MAGAZA MUTABAKAT : 4411", "A101 2231 34 MAGAZA", false)]
    [InlineData("POS ALIŞVERİŞ (YURTDIŞI) KART NO : 4412******1234 İŞYERİ : AMAZON EU SARL MUTABAKAT : 9", "AMAZON EU SARL", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : MCDONALD'S MUTABAKAT : 12", "MCDONALD'S", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : SOK MARKET", "SOK MARKET", false)] // sondaki etiket yok
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : BIM - KADIKOY PROV : 334455", "BIM - KADIKOY", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : BIM PROV NO : 334455", "BIM", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : KOCTAS REFERANS : AB12", "KOCTAS", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ:CARREFOURSA MUTABAKAT:8", "CARREFOURSA", false)]
    // Büyük/küçük harf ve Türkçe harf yazımları
    [InlineData("pos alışveriş kart no : **** işyeri : Kahve Dünyası mutabakat : 3", "Kahve Dünyası", false)]
    [InlineData("POS ALISVERIS KART NO : **** ISYERI : PETROL OFISI MUTABAKAT : 3", "PETROL OFISI", false)]
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : ŞOK MARKETLER MUTABAKAT : 3", "ŞOK MARKETLER", false)]
    // pos-satis: planda verilen biçim (doğrulanmalı)
    [InlineData("POS SATIŞ KART NO: 5555 **** İŞYERİ: OPET KADIKOY PROV: 112233", "OPET KADIKOY", false)]
    [InlineData("POS SATIS ISYERI: TEKNOSA PROV: 9", "TEKNOSA", false)]
    public void Extracts_the_merchant(string text, string merchant, bool online)
    {
        var p = BankDescriptionParser.Parse(text, null);

        Assert.NotNull(p);
        Assert.Equal((merchant, online), (p.Merchant, p.Online));
    }

    [Theory]
    [InlineData("KK ÖDEMESİ KART NO : **** ÖDEME NO : 1234")]
    [InlineData("ATM PARA ÇEKME KART NO : **** ATM : ZQX 1234 İŞLEM NO : 12")]
    [InlineData("FAST GIDEN - SELIN AKSOY - kira")]
    [InlineData("MIGROS 4521 KADIKOY")] // Mock'taki kalıpsız bankalar: çıplak ad
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : MUTABAKAT : 1")] // ad boş
    [InlineData("POS ALIŞVERİŞ KART NO : **** İŞYERİ : 12345 MUTABAKAT : 1")] // harf yok
    [InlineData("")]
    [InlineData(null)]
    public void Leaves_other_texts(string? text)
    {
        Assert.Null(BankDescriptionParser.Parse(text, "9003"));
    }

    [Fact]
    public void Bank_specific_patterns_are_tried_first()
    {
        BankTextPattern P(string name, string? bank, string merchantPattern) =>
            new(name, bank, new Regex($"^ISYERI (?<merchant>{merchantPattern})$", RegexOptions.ExplicitCapture));
        IReadOnlyList<BankTextPattern> table = [P("genel", null, ".+"), P("ege", "9002", @"\S+")];

        Assert.Equal(("ZQX", "ege"), Pick(BankDescriptionParser.Parse("ISYERI ZQX", "9002", table)));
        Assert.Equal(("ZQX", "genel"), Pick(BankDescriptionParser.Parse("ISYERI ZQX", "9001", table)));
        Assert.Equal(("ZQX MAGAZA", "genel"), Pick(BankDescriptionParser.Parse("ISYERI ZQX MAGAZA", "9002", table))); // bankanınki tutmazsa genel

        static (string, string) Pick(ParsedBankText? p) => (p!.Merchant, p.Pattern);
    }

    [Fact]
    public void Every_pattern_has_a_unique_name_and_a_merchant_group()
    {
        Assert.Equal(BankDescriptionParser.Patterns.Count, BankDescriptionParser.Patterns.Select(p => p.Name).Distinct().Count());
        Assert.All(BankDescriptionParser.Patterns, p => Assert.Contains("merchant", p.Regex.GetGroupNames()));
    }
}

public class DebitCardPairingTests
{
    private static readonly DateTimeOffset T = new(2026, 11, 16, 14, 30, 0, TimeSpan.FromHours(3));

    private static DebitLeg Leg(decimal amount, DateTimeOffset at, string bank = "9003", string currency = "TRY") =>
        new(Guid.NewGuid(), bank, amount, currency, at);

    private static IReadOnlyList<(Guid, Guid)> Pair(DebitLeg[] account, DebitLeg[] card, int window = 1) =>
        DebitCardPairing.Pair(account, card, window);

    [Fact]
    public void Exact_match()
    {
        var a = Leg(250m, T);
        var c = Leg(250m, T);
        Assert.Equal([(a.Id, c.Id)], Pair([a], [c]));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Within_one_calendar_day(int days)
    {
        var a = Leg(250m, T);
        var c = Leg(250m, T.AddDays(days));
        Assert.Single(Pair([a], [c]));
    }

    [Fact]
    public void Two_days_apart_does_not_match()
    {
        Assert.Empty(Pair([Leg(250m, T)], [Leg(250m, T.AddDays(2))]));
        Assert.Empty(Pair([Leg(250m, T)], [Leg(250m, T.AddDays(-2))]));
    }

    [Fact]
    public void Calendar_days_are_counted_in_turkish_time()
    {
        var d16Late = new DateTimeOffset(2026, 11, 16, 23, 50, 0, TimeSpan.FromHours(3));
        var d17Early = new DateTimeOffset(2026, 11, 17, 0, 10, 0, TimeSpan.FromHours(3));
        var d18Late = new DateTimeOffset(2026, 11, 18, 23, 50, 0, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(3)); // 19.11 02:50 TR
        var d18Early = new DateTimeOffset(2026, 11, 18, 0, 10, 0, TimeSpan.FromHours(3));

        Assert.Empty(Pair([Leg(10m, d16Late)], [Leg(10m, d17Early)], window: 0)); // 20 dk ama ertesi gün
        Assert.Single(Pair([Leg(10m, d17Early)], [Leg(10m, d18Early.AddHours(23))])); // ~47 saat, 1 takvim günü
        Assert.Empty(Pair([Leg(10m, d16Late)], [Leg(10m, d18Early)])); // ~24 saat, 2 takvim günü
        Assert.Empty(Pair([Leg(10m, d17Early)], [Leg(10m, d18Late)])); // UTC'de 18.11, TR'de 19.11
    }

    [Fact]
    public void Amount_currency_and_bank_must_be_the_same()
    {
        Assert.Empty(Pair([Leg(250m, T)], [Leg(250.01m, T)]));
        Assert.Empty(Pair([Leg(250m, T)], [Leg(250m, T, currency: "USD")]));
        Assert.Empty(Pair([Leg(250m, T)], [Leg(250m, T, bank: "9001")]));
    }

    [Fact]
    public void Nearest_of_two_candidates_wins()
    {
        var sameDay = Leg(80m, T.AddHours(-3));
        var nextDay = Leg(80m, T.AddDays(1));
        var card = Leg(80m, T);
        Assert.Equal([(sameDay.Id, card.Id)], Pair([nextDay, sameDay], [card]));
    }

    [Fact]
    public void Tie_between_candidates_leaves_the_row_unmatched()
    {
        var before = Leg(80m, T.AddHours(-2));
        var after = Leg(80m, T.AddHours(2));
        Assert.Empty(Pair([before, after], [Leg(80m, T)]));
    }

    [Fact]
    public void Same_amount_twice_on_one_day_pairs_by_time()
    {
        // İki kahve: her biri kendi saatine yakın olanla.
        var a1 = Leg(95m, T.AddHours(-4));
        var a2 = Leg(95m, T);
        var c1 = Leg(95m, T.AddHours(-4));
        var c2 = Leg(95m, T);
        Assert.Equal(new HashSet<(Guid, Guid)> { (a1.Id, c1.Id), (a2.Id, c2.Id) }, Pair([a1, a2], [c2, c1]).ToHashSet());
    }

    [Fact]
    public void Unmatched_rows_on_either_side_stay_unmatched()
    {
        var a = Leg(250m, T);
        var c = Leg(250m, T);
        var onlyAccount = Leg(40m, T);
        var onlyCard = Leg(60m, T);
        Assert.Equal([(a.Id, c.Id)], Pair([a, onlyAccount], [c, onlyCard]));
    }

    [Fact]
    public void Each_row_is_used_once()
    {
        var a = Leg(250m, T);
        Assert.Single(Pair([a], [Leg(250m, T), Leg(250m, T.AddDays(1))]));
    }
}
