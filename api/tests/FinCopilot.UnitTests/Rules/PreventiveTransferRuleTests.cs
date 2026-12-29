using System.Globalization;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Rules;

/// <summary>D20 tek aktarım kuralı: tutar ufka bağlı değil, kaynak D + 30 güne kadar korunur, pay hedeftir, kapasite paylaşılır.</summary>
public class PreventiveTransferRuleTests
{
    private static readonly FinancialParameters P = CardCycleCalculatorTests.P;
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private static readonly Guid T = Guid.NewGuid(), T2 = Guid.NewGuid(), S = Guid.NewGuid();

    private static CashAccount Acc(Guid id, string name, decimal balance, string kod = "9002") => new(id, name, "Ege", kod, balance, false, 0m);

    private static CashflowResult Run(DateOnly until, IReadOnlyList<CashAccount> accounts, IReadOnlyList<CashEvent> events) =>
        CashflowProjector.Project(new CashflowInput(D("2027-01-01"), until, accounts, events, 1_000m, P));

    [Fact]
    public void Source_keeps_its_payment_right_after_the_risk_day()
    {
        // T 03.01'de −1.000 → pay dahil 2.000; S 5.000, 04.01'de 2.500 ödeme → D + 30'a kadar en düşük 2.500 → kapasite 1.500
        var r = Run(D("2027-01-10"), [Acc(T, "Kira", 0m), Acc(S, "Birikim", 5_000m)],
            [new CashEvent(D("2027-01-03"), T, -1_000m, "expense", "Kira"), new CashEvent(D("2027-01-04"), S, -2_500m, "expense", "Okul")]);
        var t = Assert.Single(r.Transfers);
        Assert.Equal((2_000m, 1_500m, 0m), (t.Needed, t.Amount, t.Shortfall));
        // Kaynak ödemeden sonra tam güvenlik payında kalır, eksiye düşmez
        Assert.Equal((1_000m, D("2027-01-04")), t.Balances!.Where(b => b.Role == "source").Select(b => (b.LowestWith, b.LowestWithDate)).Single());
        Assert.Equal(500m, t.Balances!.Single(b => b.Role == "target").LowestWith);
        Assert.True(Assert.Single(r.KnownRisks!).Rescued);
    }

    [Fact]
    public void Buffer_is_a_goal_shortfall_is_only_below_zero()
    {
        var events = new[] { new CashEvent(D("2027-01-03"), T, -1_000m, "expense", "Kira") };
        // Kapasite 600 < eksi 1.000 → 600 aktar, 400 eksik, kurtarılamadı
        var r = Run(D("2027-01-10"), [Acc(T, "Kira", 0m), Acc(S, "Birikim", 1_600m)], events);
        var t = Assert.Single(r.Transfers);
        Assert.Equal((600m, 400m), (t.Amount, t.Shortfall));
        Assert.EndsWith("Kalan 400,00 TL için başka hesaplarında yeterli para yok.", t.Text);
        Assert.False(Assert.Single(r.KnownRisks!).Rescued);

        // Kapasite 1.200: eksi kapanır, pay yarım kalır → eksik yok, "yetmiyor" yazmaz
        r = Run(D("2027-01-10"), [Acc(T, "Kira", 0m), Acc(S, "Birikim", 2_200m)], events);
        t = Assert.Single(r.Transfers);
        Assert.Equal((2_000m, 1_200m, 0m), (t.Needed, t.Amount, t.Shortfall));
        Assert.DoesNotContain("yeterli para yok", t.Text);
        Assert.True(Assert.Single(r.KnownRisks!).Rescued);
    }

    [Fact]
    public void Transfers_from_the_same_source_share_its_capacity()
    {
        // S 4.000 → kapasite 3.000; T 02.01'de −1.000 (2.000 alır), T2 04.01'de −1.000 (kalan 1.000'i alır)
        var r = Run(D("2027-01-10"), [Acc(T, "Kira", 0m), Acc(T2, "Fatura", 0m), Acc(S, "Birikim", 4_000m)],
            [new CashEvent(D("2027-01-02"), T, -1_000m, "expense", "Kira"), new CashEvent(D("2027-01-04"), T2, -1_000m, "expense", "Fatura")]);
        Assert.Equal([(T, 2_000m, 0m), (T2, 1_000m, 0m)], r.Transfers.Select(t => (t.AccountId, t.Amount, t.Shortfall)).ToList());
        Assert.Equal(3_000m, r.Transfers.SelectMany(t => t.Steps).Where(s => s.AccountId == S).Sum(s => s.Amount));
        Assert.All(r.Transfers, t => Assert.Equal(1_000m, t.Balances!.Single(b => b.AccountId == S).LowestWith));
    }

    [Theory]
    [InlineData("2027-01-05")]
    [InlineData("2027-01-31")]
    [InlineData("2027-03-01")]
    public void Amount_does_not_depend_on_the_horizon(string until)
    {
        // Kaynakta 20.01'de büyük ödeme: 30 günlük pencere hep içinde; 15.02'deki ödeme pencere dışında
        var r = Run(D(until), [Acc(T, "Kira", 500m), Acc(S, "Birikim", 9_000m)],
            [
                new CashEvent(D("2027-01-03"), T, -2_000m, "expense", "Kira"),
                new CashEvent(D("2027-01-20"), S, -5_000m, "expense", "Okul"),
                new CashEvent(D("2027-02-15"), S, -2_500m, "expense", "Sigorta"),
            ]);
        var t = r.Transfers.First();
        Assert.Equal((D("2027-01-03"), 2_500m, 2_500m), (t.Before, t.Needed, t.Amount));
    }

    [Fact]
    public void Only_card_estimates_are_not_known_risks()
    {
        // Kart olayının tahmini kısmı bilinen bakiyeye girmez → aktarım yok (8A: yalnız eğilim)
        var r = Run(D("2027-01-10"), [Acc(T, "Kart hesabı", 500m), Acc(S, "Birikim", 9_000m)],
            [new CashEvent(D("2027-01-04"), T, -1_500m, "card", "Kart", Estimated: 1_200m)]);
        Assert.Empty(r.Transfers);
        Assert.Empty(r.KnownRisks!);
    }
}
