using System.Globalization;
using FinCopilot.Domain.Rules;

namespace FinCopilot.UnitTests.Rules;

/// <summary>Kart önerisi ve ödeme planı (İP5-3); beklenen değerler elle hesaplandı.</summary>
public class CardRecommenderTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);

    // Kesim 10.01, son ödeme 20.01 (10 gün sonra).
    private static CardOption Card(string name = "A", string statement = "2027-01-10", string due = "2027-01-20", decimal? available = 50_000m,
        decimal? limit = 100_000m, bool overdue = false, bool inclusive = true, string source = "bank") =>
        new(Guid.NewGuid(), name, "Banka " + name, D(statement), D(due), limit, available, source, overdue, inclusive);

    [Theory]
    [InlineData("2027-01-09", true, "2027-01-10", 11)]  // kesimden 1 gün önce → bu dönem: 20.01 − 09.01
    [InlineData("2027-01-10", true, "2027-01-10", 10)]  // kesim günü → bu dönem
    [InlineData("2027-01-11", true, "2027-02-10", 40)]  // 1 gün sonra → sonraki: 20.02 − 11.01
    [InlineData("2027-01-10", false, "2027-02-10", 41)] // ayar false: kesim günü sonraki döneme
    public void Purchase_falls_into_the_statement_by_cutoff_rule(string date, bool inclusive, string statement, int days)
    {
        var r = CardRecommender.Recommend([Card(inclusive: inclusive)], 1_000m, D(date));

        Assert.Equal((D(statement), days), (r.Recommended!.StatementDate, r.Recommended.InterestFreeDays));
    }

    [Fact]
    public void Cutoff_day_purchase_carries_a_note_and_wait_tip()
    {
        var c = CardRecommender.Recommend([Card()], 1_000m, D("2027-01-10")).Recommended!;

        Assert.Contains(c.Notes, n => n.Contains("ertesi gün kaydederse"));
        // 1 gün beklersen 11.01 → 20.02: 40 gün; şimdi 10 → 30 gün daha
        Assert.Contains(c.Notes, n => n.Contains("1 gün beklersen") && n.Contains("30 gün daha faizsiz"));
    }

    [Fact]
    public void Longest_interest_free_period_wins_and_ties_go_to_the_larger_limit()
    {
        var early = Card("Erken", statement: "2027-01-05", due: "2027-01-15");
        var late = Card("Geç", statement: "2027-01-12", due: "2027-01-22", available: 10_000m);
        var lateBig = Card("Geç büyük", statement: "2027-01-12", due: "2027-01-22", available: 30_000m);

        var r = CardRecommender.Recommend([early, late, lateBig], 1_000m, D("2027-01-06"));

        // 06.01: erken kartta sonraki dönem (15.02, 40 gün); geç kartlarda bu dönem (22.01, 16 gün)
        Assert.Equal("Erken", r.Recommended!.Card.Name);
        Assert.Equal(40, r.Recommended.InterestFreeDays);
        Assert.Equal(["Geç büyük", "Geç"], r.Alternatives.Select(a => a.Card.Name));
    }

    [Fact]
    public void Insufficient_limit_and_overdue_cards_are_excluded()
    {
        var r = CardRecommender.Recommend(
            [Card("Az", available: 500m), Card("Gecikmede", overdue: true), Card("Bilinmiyor", available: null)], 1_000m, D("2027-01-05"));

        Assert.Null(r.Recommended);
        Assert.Equal(3, r.Excluded.Count);
        Assert.Contains(r.Excluded, e => e.Card.Name == "Gecikmede" && e.Reason.Contains("gecikmede"));
        Assert.Contains("Uygun kredi kartı yok", r.Explanation);
    }

    [Fact]
    public void Card_over_ninety_percent_after_purchase_goes_last_but_is_not_excluded()
    {
        // Uzun süreli kart: 10.000 limit, 1.500 kalan; 1.000 harcama → kalan 500, kullanım %95
        var tight = Card("Dolu", statement: "2027-01-05", due: "2027-01-15", available: 1_500m, limit: 10_000m);
        var roomy = Card("Boş", statement: "2027-01-12", due: "2027-01-22");

        var r = CardRecommender.Recommend([tight, roomy], 1_000m, D("2027-01-06"));

        Assert.Equal("Boş", r.Recommended!.Card.Name);
        var last = Assert.Single(r.Alternatives);
        Assert.True(last.HighUtilization);
        Assert.Equal(0.95m, last.UtilizationAfter);
        Assert.Equal(40, last.InterestFreeDays); // sırası düştü, faizsiz günü daha uzun
    }

    [Fact]
    public void Installment_purchase_needs_the_total_amount_in_limit()
    {
        // 6 × 2.000 = 12.000 toplam; kalan limit 10.000 → aday değil
        var r = CardRecommender.Recommend([Card(available: 10_000m)], 12_000m, D("2027-01-05"));

        Assert.Null(r.Recommended);
        Assert.Contains("yetmiyor", Assert.Single(r.Excluded).Reason);
    }

    [Fact]
    public void Month_end_cutoff_is_clamped()
    {
        // Kesim 31.01, son ödeme 10.02; 01.02 harcaması → kesim 28.02, son ödeme 10.03 (aradaki 10 gün korunur)
        var c = CardRecommender.Recommend([Card(statement: "2027-01-31", due: "2027-02-10")], 100m, D("2027-02-01")).Recommended!;

        Assert.Equal((D("2027-02-28"), D("2027-03-10")), (c.StatementDate, c.DueDate));
    }
}

public class CardPaymentPlannerTests
{
    private static readonly FinancialParameters P = CardCycleCalculatorTests.P;
    private static DateOnly D(string iso) => DateOnly.Parse(iso, CultureInfo.InvariantCulture);
    private const string CardBank = "9001";

    private static SourceAccount Acc(string name, decimal balance, string bank = CardBank, decimal obligations = 0, decimal kmh = 0,
        params ExpectedIncome[] incomes) =>
        new(Guid.NewGuid(), name, "Banka " + bank, bank, balance, kmh, obligations, incomes);

    // Kesim 05.01, son ödeme 15.01, sonraki kesim 05.02 (31 gün); dönem borcu 10.000, asgari 2.000; bugün 08.01; tampon 1.000.
    private static PaymentPlanInput Input(decimal debt = 10_000m, decimal min = 2_000m, decimal unattributed = 0, params SourceAccount[] accounts) =>
        new(CardBank, "Banka 9001", D("2027-01-05"), D("2027-02-05"), D("2027-01-15"), debt, debt, min, 1_000m, unattributed, accounts, D("2027-01-08"));

    [Fact]
    public void Single_account_covers_after_obligations_and_buffer()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("Vadesiz", 14_000m, obligations: 2_500m)]), P);

        // 14.000 − 2.500 = 11.500 ≥ 10.000 + 1.000 tampon
        Assert.Equal(PaymentPlanStatus.Full, plan.Status);
        var step = Assert.Single(plan.Steps);
        Assert.Equal((10_000m, false), (step.Amount, step.Transfer));
    }

    [Fact]
    public void Obligations_without_account_are_deducted_once_like_the_buffer()
    {
        var plan = CardPaymentPlanner.Plan(Input(unattributed: 600m, accounts: [Acc("Vadesiz", 11_500m)]), P);

        // 11.500 − 1.000 − 600 = 9.900 < 10.000 → tam değil, 9.900 kısmi
        Assert.Equal((PaymentPlanStatus.Partial, 9_900m), (plan.Status, plan.PayAmount));
    }

    [Fact]
    public void Two_accounts_together_give_a_two_step_plan_with_fast_from_the_other_bank()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("Küçük", 2_000m), Acc("Büyük", 9_500m, bank: "9002")]), P);

        // 11.500 − 1.000 = 10.500 ≥ 10.000; önce büyük (9.500, başka banka → FAST), sonra küçük 500
        Assert.Equal(PaymentPlanStatus.Full, plan.Status);
        Assert.Equal([("Büyük", 9_500m, true), ("Küçük", 500m, false)], plan.Steps.Select(s => (s.AccountName, s.Amount, s.Transfer)));
        Assert.Contains("FAST", plan.Steps[0].Text);
    }

    [Fact]
    public void Card_bank_account_is_preferred_when_one_account_is_enough()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("Başka", 30_000m, bank: "9002"), Acc("Kendi", 12_000m)]), P);

        Assert.Equal("Kendi", Assert.Single(plan.Steps).AccountName);
    }

    [Fact]
    public void Salary_five_days_before_due_gives_the_second_scenario()
    {
        var plan = CardPaymentPlanner.Plan(
            Input(accounts: [Acc("Maaş", 3_000m, incomes: new ExpectedIncome(D("2027-01-10"), 20_000m, "Maaş"))]), P);

        Assert.Equal((PaymentPlanStatus.FullAfterIncome, "info", D("2027-01-10")), (plan.Status, plan.Severity, plan.PayFrom));
        Assert.Contains("Maaş 10.01.2027 tarihinde gelince yeterli; 10.01.2027–15.01.2027 arasında öde", plan.Explanation);
    }

    [Fact]
    public void Income_later_than_two_days_before_due_is_not_counted()
    {
        // 14.01 > 15.01 − 2: sayılmaz (handler zaten süzer; planlayıcı da süzer)
        var plan = CardPaymentPlanner.Plan(
            Input(accounts: [Acc("Maaş", 3_000m, incomes: new ExpectedIncome(D("2027-01-14"), 20_000m, "Maaş"))]), P);

        Assert.Equal((PaymentPlanStatus.Partial, 2_000m), (plan.Status, plan.PayAmount));
    }

    [Fact]
    public void Partial_payment_reports_remaining_and_interest()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("Vadesiz", 7_000m)]), P);

        // ödenebilir 6.000, kalan 4.000 × %3,25 × 31/30 = 134,33; vergi 20,15 + 20,15; toplam 174,63
        Assert.Equal((PaymentPlanStatus.Partial, "warning", 6_000m, 4_000m), (plan.Status, plan.Severity, plan.PayAmount, plan.RemainingAfter));
        Assert.Equal((134.33m, 40.30m, 174.63m), (plan.Interest!.Interest, plan.Interest.Taxes, plan.Interest.Total));
        Assert.Contains(plan.Notes, n => n.Contains("gecikme faizinden"));
    }

    [Fact]
    public void Not_even_the_minimum_gives_shortfall_and_late_interest()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("Vadesiz", 1_800m)]), P);

        // ödenebilir 800, asgari 2.000 → eksik 1.200; gecikme %3,55 × 21 gün (15.01 → 05.02) / 30 = 29,82; × 1,30 = 38,77
        Assert.Equal((PaymentPlanStatus.Shortfall, "critical", 800m, 1_200m), (plan.Status, plan.Severity, plan.PayAmount, plan.Shortfall));
        Assert.Equal(38.77m, plan.LateInterest);
        Assert.Contains(plan.Notes, n => n.Contains("Bankanızla iletişime geçin"));
    }

    [Fact]
    public void Account_in_kmh_is_not_a_source_and_kmh_is_never_proposed()
    {
        var plan = CardPaymentPlanner.Plan(Input(accounts: [Acc("KMH'de", -3_000m, kmh: 3_000m), Acc("Vadesiz", 12_000m)]), P);

        Assert.Equal("Vadesiz", Assert.Single(plan.Steps).AccountName);
        Assert.Contains(plan.Notes, n => n.Contains("KMH ve nakit avans önerilmez") && n.Contains("%4,25") && n.Contains("%3,25–4,25"));
    }

    [Fact]
    public void Paid_card_needs_no_plan()
    {
        var plan = CardPaymentPlanner.Plan(Input(debt: 0, min: 0, accounts: [Acc("Vadesiz", 100m)]), P);

        Assert.Equal((PaymentPlanStatus.Paid, 0), (plan.Status, plan.Steps.Count));
    }
}
