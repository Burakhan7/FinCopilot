using System.Globalization;
using FinCopilot.Application.Forecast;

namespace FinCopilot.UnitTests.Forecast;

/// <summary>Simülasyon cevabının öncelik sırası ve her sınırı: cannot → strained → already_negative → can.</summary>
public class SimulationVerdictTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private static readonly Guid Esnek = Guid.NewGuid();

    private static SimulationScenarioDto Sc(DateOnly? firstNegative = null, decimal deficit = 0, params KnownRiskDto[] risks) =>
        new(5_000m, D("2027-01-20"), firstNegative, 500m, deficit, [], risks);

    private static SimulationMonthDto M(int month, string reliability, bool risky, bool riskyBefore = false) =>
        new(2027, month, reliability, 5_000m, 4_000m, 1_000m, risky, riskyBefore);

    private static KnownRiskDto R(string day, bool rescued) => new(Esnek, "Esnek Hesap", D(day), rescued);

    private static (string Verdict, string Reason, string Text) Decide(SimulationScenarioDto b, SimulationScenarioDto a,
        IReadOnlyList<SimulationMonthDto>? months = null, bool income = true) =>
        SimulationVerdicts.Decide(b, a, months ?? [M(1, "estimate", false)], income, 1_000m);

    [Fact]
    public void Total_going_negative_for_the_first_time_cannot()
    {
        var v = Decide(Sc(), Sc(D("2027-02-10")));
        Assert.Equal(("cannot", "total_negative"), (v.Verdict, v.Reason));
        Assert.Contains("10.02.2027", v.Text);
    }

    [Fact]
    public void Total_going_negative_earlier_cannot_same_day_is_already_negative()
    {
        var v = Decide(Sc(D("2027-02-20")), Sc(D("2027-02-10")));
        Assert.Equal(("cannot", "total_earlier"), (v.Verdict, v.Reason));
        Assert.Contains("20.02.2027", v.Text);
        Assert.Contains("10.02.2027", v.Text);

        v = Decide(Sc(D("2027-02-20")), Sc(D("2027-02-20")));
        Assert.Equal(("already_negative", "already_negative"), (v.Verdict, v.Reason));
    }

    [Fact]
    public void Pulling_an_existing_negative_date_less_than_seven_days_is_already_negative_d21()
    {
        // Zeynep: 20.02 → 19.02 (1 gün) — kaldıramazsın değil, iki tarih yazılı.
        var v = Decide(Sc(D("2027-02-20")), Sc(D("2027-02-19")), income: false);
        Assert.Equal(("already_negative", "already_negative"), (v.Verdict, v.Reason));
        Assert.Contains("20.02.2027", v.Text);
        Assert.Contains("19.02.2027", v.Text);
        Assert.Contains("yalnız 1 gün öne çekiyor", v.Text);
        // Sınır: 6 gün already_negative, 7 gün cannot; eşik parametreden.
        Assert.Equal("already_negative", Decide(Sc(D("2027-02-20")), Sc(D("2027-02-14"))).Verdict);
        Assert.Equal(("cannot", "total_earlier"), Pick(Decide(Sc(D("2027-02-20")), Sc(D("2027-02-13")))));
        Assert.Equal("cannot", SimulationVerdicts.Decide(Sc(D("2027-02-20")), Sc(D("2027-02-19")), [M(1, "estimate", false)], true, 1_000m, minEarlierDays: 1).Verdict);

        // Zeynep: Esnek aynı gün (04.01) eksiye düşüyor, harcamayla yalnız "kurtarılamaz" oluyor (sonraki aktarım toplamın eksi
        // olduğu güne denk geliyor) → already_negative. Hesabı daha erken düşürürse yine cannot.
        Assert.Equal("already_negative",
            Decide(Sc(D("2027-02-20"), risks: R("2027-01-04", true)), Sc(D("2027-02-19"), risks: R("2027-01-04", false))).Verdict);
        Assert.Equal(("cannot", "account_unrescuable"),
            Pick(Decide(Sc(D("2027-02-20"), risks: R("2027-01-04", true)), Sc(D("2027-02-19"), risks: R("2027-01-02", false)))));
    }

    [Fact]
    public void Account_that_no_transfer_can_cover_cannot_rescued_one_is_strained()
    {
        Assert.Equal(("cannot", "account_unrescuable"), Pick(Decide(Sc(), Sc(risks: R("2027-01-04", false)))));
        Assert.Equal(("strained", "account_transfer"), Pick(Decide(Sc(), Sc(risks: R("2027-01-04", true)))));
        // Harcama olmadan da aynı gün aynı durum → harcamanın getirdiği risk değil
        Assert.Equal(("can", "none"), Pick(Decide(Sc(risks: R("2027-01-04", true)), Sc(risks: R("2027-01-04", true)))));
        // Öne çekiyor ya da kurtarılabilir olanı kurtarılamaz yapıyor
        Assert.Equal(("strained", "account_transfer"), Pick(Decide(Sc(risks: R("2027-01-10", true)), Sc(risks: R("2027-01-04", true)))));
        Assert.Equal(("cannot", "account_unrescuable"), Pick(Decide(Sc(risks: R("2027-01-04", true)), Sc(risks: R("2027-01-04", false)))));
    }

    [Fact]
    public void Buffer_broken_is_strained()
    {
        Assert.Equal(("strained", "buffer"), Pick(Decide(Sc(), Sc(), [M(1, "estimate", true)])));
        Assert.Equal(("strained", "buffer"), Pick(Decide(Sc(), Sc(deficit: 300m))));
        // Harcama olmadan da riskli olan ay yeni değildir
        Assert.Equal(("can", "none"), Pick(Decide(Sc(), Sc(), [M(1, "estimate", true, riskyBefore: true)])));
    }

    [Fact]
    public void Only_rough_months_becoming_risky_is_strained()
    {
        var v = Decide(Sc(), Sc(), [M(1, "estimate", false), M(5, "rough", true)]);
        Assert.Equal(("strained", "rough_months"), (v.Verdict, v.Reason));
        Assert.Contains("Mayıs 2027 (kaba tahmin)", v.Text);
    }

    [Fact]
    public void Cannot_wins_over_strained_and_strained_over_already_negative()
    {
        Assert.Equal("cannot", Decide(Sc(), Sc(D("2027-02-10"), 300m, R("2027-01-04", true)), [M(1, "estimate", true)]).Verdict);
        Assert.Equal("strained", Decide(Sc(D("2027-02-20")), Sc(D("2027-02-20"), risks: R("2027-01-04", true))).Verdict);
    }

    [Fact]
    public void Already_negative_names_both_dates_and_the_missing_income()
    {
        var v = Decide(Sc(D("2027-02-20")), Sc(D("2027-02-20")), income: false);
        Assert.Equal("already_negative", v.Verdict);
        Assert.Contains("20.02.2027", v.Text);
        Assert.EndsWith("Düzenli gelir bulunamadığı için gelecek gelirlerin hesaba katılmadı.", v.Text);
        Assert.DoesNotContain("Düzenli gelir", Decide(Sc(D("2027-02-20")), Sc(D("2027-02-20"))).Text);
    }

    [Fact]
    public void Nothing_changes_can()
    {
        var v = Decide(Sc(), Sc());
        Assert.Equal(("can", "none"), (v.Verdict, v.Reason));
        Assert.StartsWith("Kaldırırsın", v.Text);
    }

    private static (string, string) Pick((string Verdict, string Reason, string Text) v) => (v.Verdict, v.Reason);
}
