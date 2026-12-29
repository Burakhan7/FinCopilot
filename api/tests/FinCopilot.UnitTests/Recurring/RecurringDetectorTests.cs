using FinCopilot.Application.Recurring;
using FinCopilot.Domain.Enrichment;

namespace FinCopilot.UnitTests.Recurring;

/// <summary>İP4-5 düzenli kalem tespiti (kararlar 21.12.2026).</summary>
public class RecurringDetectorTests
{
    private static readonly RecurringOptions O = new();
    private static readonly DateOnly Start = new(2026, 1, 5);
    private static readonly int Kira = CategoryCatalog.IdOf("kira");
    private static readonly int Elektrik = CategoryCatalog.IdOf("elektrik");

    private static RecurringTx Tx(DateOnly date, decimal amount, string key = "k", string direction = "B", string kind = "account",
        string? islTur = null, string? islAmc = null, int? category = null, bool person = false) => new()
    {
        Id = Guid.NewGuid(), Source = kind, Key = key, Name = key, At = new DateTimeOffset(date.ToDateTime(new TimeOnly(10, 0)), TimeSpan.FromHours(3)),
        Date = date, Amount = amount, Direction = direction, Kind = kind, IslTur = islTur, IslAmc = islAmc, CategoryId = category,
        IsPersonTransfer = person,
    };

    /// <summary>Ayın aynı günü, verilen tutarlarla aylık seri.</summary>
    private static List<RecurringTx> Monthly(IEnumerable<decimal> amounts, Func<DateOnly, decimal, RecurringTx>? make = null) =>
        amounts.Select((a, i) => (make ?? ((d, x) => Tx(d, x, islTur: "FAST", islAmc: "01", category: Kira)))(Start.AddMonths(i), a)).ToList();

    private static RecurringSeries Single(IEnumerable<RecurringTx> txs, DateOnly? today = null) =>
        Assert.Single(RecurringDetector.Detect(txs, today ?? Start.AddMonths(12), O));

    private static decimal[] Repeat(decimal a, int n) => Enumerable.Repeat(a, n).ToArray();

    // ---------------------------------------------------------------- tutar seviyesi

    [Fact]
    public void Rent_raise_becomes_the_new_level_after_the_second_payment()
    {
        // Mehmet: 32.000 → 41.600. İlk 41.600 tek başına seviyeyi değiştirmez.
        var first = Single(Monthly([.. Repeat(32000, 8), 41600]), Start.AddMonths(8));
        Assert.Equal(32000m, first.ExpectedAmount);
        Assert.Null(first.PreviousAmount);

        var txs = Monthly([.. Repeat(32000, 8), 41600, 41600, 41600]);
        var s = Single(txs, Start.AddMonths(10));
        Assert.Equal((RecurringTypes.Rent, "islAmc", 30), (s.Type, s.Source, s.PeriodDays));
        Assert.Equal(41600m, s.ExpectedAmount);
        Assert.Equal(32000m, s.PreviousAmount);
        Assert.Equal(txs[8].At, s.AmountChangedAt);
        Assert.False(s.AmountVariable);
        Assert.False(s.PriceIncrease); // yalnız abonelikte
    }

    [Fact]
    public void Single_different_payment_does_not_change_the_level()
    {
        var s = Single(Monthly([32000, 32000, 32000, 35000, 32000, 32000]), Start.AddMonths(5));
        Assert.Equal(32000m, s.ExpectedAmount);
        Assert.Null(s.PreviousAmount);
    }

    [Fact]
    public void Double_payment_covers_two_periods_and_keeps_the_level()
    {
        // Ocak–Nisan 32.000, Mayıs'ta iki aylık 64.000, Temmuz'da yine 32.000.
        var txs = Monthly(Repeat(32000, 5)).ToList();
        txs[4] = Tx(Start.AddMonths(4), 64000, islTur: "FAST", islAmc: "01", category: Kira);
        txs.Add(Tx(Start.AddMonths(6), 32000, islTur: "FAST", islAmc: "01", category: Kira));
        var s = Single(txs, Start.AddMonths(6));
        Assert.Equal((30, 32000m), (s.PeriodDays, s.ExpectedAmount));
        Assert.Null(s.PreviousAmount);
        Assert.Equal(Start.AddMonths(7), s.NextExpectedDate);

        var paidAhead = Single(txs.Take(5), Start.AddMonths(4));
        Assert.Equal(Start.AddMonths(6), paidAhead.NextExpectedDate); // 64.000: sonraki beklenen iki ay sonra
    }

    [Fact]
    public void Decrease_is_also_a_level_change()
    {
        var s = Single(Monthly([.. Repeat(32000, 5), 25000, 25000]), Start.AddMonths(6));
        Assert.Equal((25000m, 32000m), (s.ExpectedAmount, s.PreviousAmount));
        // Tolerans içindeki küçük düşüş (%12,5) seviye değişimi değildir; beklenen son 3'ün medyanıyla kayar.
        var small = Single(Monthly([.. Repeat(32000, 5), 28000, 28000]), Start.AddMonths(6));
        Assert.Equal((28000m, (decimal?)null), (small.ExpectedAmount, small.PreviousAmount));
    }

    [Fact]
    public void Subscription_price_increase_over_five_percent_is_flagged()
    {
        var netflix = Enumerable.Range(0, 8).Select(i => Tx(Start.AddMonths(i), i < 6 ? 189.99m : 229.99m, "netflix", kind: "card",
            category: CategoryCatalog.IdOf("abonelik"))).ToList();
        var s = Single(netflix, Start.AddMonths(7));
        Assert.Equal(RecurringTypes.Subscription, s.Type);
        Assert.True(s.PriceIncrease);
        Assert.Equal(189.99m, s.PreviousAmount);

        // Tolerans içinde (%10) ama %5'ten fazla artış: seviye değişmeden işaretlenir.
        var small = Enumerable.Range(0, 5).Select(i => Tx(Start.AddMonths(i), i < 4 ? 100m : 106m, "spotify", kind: "card",
            category: CategoryCatalog.IdOf("abonelik"))).ToList();
        Assert.True(Single(small, Start.AddMonths(4)).PriceIncrease);
        var tiny = small.Take(4).Append(Tx(Start.AddMonths(4), 103m, "spotify", kind: "card", category: CategoryCatalog.IdOf("abonelik")));
        Assert.False(Single(tiny, Start.AddMonths(4)).PriceIncrease);
    }

    // ---------------------------------------------------------------- D22 vergi ve SGK

    [Fact]
    public void Quarterly_tax_with_varying_amount_is_a_tax_item_with_variable_amount()
    {
        // Zeynep'in geçici vergisi (Mock): Ocak/Nisan/Temmuz/Ekim 17'si, tutar ±%30.
        decimal[] amounts = [13741.68m, 11294.16m, 18316.31m, 13923.94m];
        var txs = amounts.Select((a, i) => Tx(new DateOnly(2026, 1, 17).AddMonths(3 * i), a, "gib", islTur: "VERGI_ODEMESI",
            category: CategoryCatalog.IdOf("vergi-sgk"))).ToList();
        var s = Single(txs, new DateOnly(2026, 12, 30));
        Assert.Equal((RecurringTypes.Tax, 90, 17), (s.Type, s.PeriodDays, s.DayOfMonth));
        Assert.True(s.AmountVariable);
        Assert.Equal(13923.94m, s.ExpectedAmount); // son 3'ün medyanı
        Assert.Equal(18316.31m, s.ForecastAmount); // gider: son 3'ün en yükseği
        Assert.Equal(new DateOnly(2027, 1, 17), s.NextExpectedDate);
        Assert.Equal(RecurringActivity.Active, s.Activity);

        // Bağ-Kur primi (SGK_ODEMESI, aylık, kayan tutar) da aynı tür.
        var bagkur = Single(Monthly([9500, 9800, 10200, 10700, 11300, 12069.34m], (d, a) => Tx(d, a, "sgk", islTur: "SGK_ODEMESI")), Start.AddMonths(5));
        Assert.Equal(RecurringTypes.Tax, bagkur.Type);
    }

    [Fact]
    public void Same_varying_amounts_without_a_tax_islTur_stay_out()
    {
        // Rastgele tutarlı düzenli tarihli seri (tip ipucu yok) kalem olmaz: tutar tutarlılığı kuralı değişmedi.
        decimal[] amounts = [13741.68m, 11294.16m, 18316.31m, 13923.94m];
        var txs = amounts.Select((a, i) => Tx(new DateOnly(2026, 1, 17).AddMonths(3 * i), a, "x", islTur: "EFT")).ToList();
        Assert.Empty(RecurringDetector.Detect(txs, new DateOnly(2026, 12, 30), O));
        // Vergi tipi de en az 3 işlem ister.
        var two = amounts.Take(2).Select((a, i) => Tx(new DateOnly(2026, 1, 17).AddMonths(3 * i), a, "gib", islTur: "VERGI_ODEMESI")).ToList();
        Assert.Empty(RecurringDetector.Detect(two, new DateOnly(2026, 6, 30), O));
    }

    // ---------------------------------------------------------------- değişken tutar

    [Fact]
    public void Seasonal_bill_is_amount_variable()
    {
        decimal[] winter = [1900, 1700, 1300, 900, 600, 500, 550, 700, 900, 1300, 1700, 2100];
        var s = Single(winter.Select((a, i) => Tx(Start.AddMonths(i), a, "gaz", islTur: "KURUM_FATURA_ODEMESI",
            category: CategoryCatalog.IdOf("dogalgaz"))));
        Assert.Equal(RecurringTypes.Bill, s.Type);
        Assert.True(s.AmountVariable);
        Assert.Null(s.PreviousAmount); // değişkende seviye değişimi çalışmaz
        Assert.Equal(1700m, s.ExpectedAmount); // son 3'ün medyanı
        Assert.Equal(2100m, s.ForecastAmount); // gider: son 3'ün en yükseği

        var electric = Single(Monthly([1100, 1150, 900, 1300, 1600, 1500, 1000, 950], (d, a) => Tx(d, a, "elektrik",
            islTur: "KURUM_FATURA_ODEMESI", category: Elektrik)), Start.AddMonths(7));
        Assert.True(electric.AmountVariable);
    }

    [Fact]
    public void Allowance_with_varying_amounts_is_transfer_in_and_forecasts_the_lowest_of_last_three()
    {
        // Ayşe: harçlık FAST, kişiden, aralıklar 27–34 gün, tutar ±%25.
        int[] gaps = [32, 29, 28, 30, 32, 34, 27, 30, 33, 27, 31];
        decimal[] amounts = [3750, 4800, 5650, 5950, 5700, 4150, 4450, 4000, 5000, 5100, 3900, 5800];
        var d = Start;
        var txs = new List<RecurringTx>();
        for (var i = 0; i < amounts.Length; i++)
        {
            txs.Add(Tx(d, amounts[i], "iban:TR12***5678:A", "A", islTur: "FAST", islAmc: "07",
                category: CategoryCatalog.IdOf("burs-harclik"), person: true));
            if (i < gaps.Length) d = d.AddDays(gaps[i]);
        }
        var s = Single(txs, d);
        Assert.Equal((RecurringTypes.TransferIn, 30, "A"), (s.Type, s.PeriodDays, s.Direction));
        Assert.True(s.AmountVariable);
        Assert.Equal(5100m, s.ExpectedAmount); // 5000, 5100, 3900, 5800 → son 3: 5100, 3900, 5800
        Assert.Equal(3900m, s.ForecastAmount);
    }

    [Fact]
    public void Allowance_with_two_equal_payments_in_the_window_is_still_variable()
    {
        // 22.12.2026 Mock penceresi: son 6'da ardışık değişim medyanı %7,4 (eski kural sabit derdi); 2 değişim > %10.
        var s = Single(Monthly([5000, 5650, 5400, 4050, 3750, 6200, 6200], (d, a) => Tx(d, a, "iban:TR12***5678:A", "A",
            islTur: "FAST", islAmc: "07", category: CategoryCatalog.IdOf("burs-harclik"), person: true)), Start.AddMonths(6));
        Assert.Equal(RecurringTypes.TransferIn, s.Type);
        Assert.True(s.AmountVariable);
        Assert.Equal(3750m, s.ForecastAmount); // gelir: son 3'ün en düşüğü
    }

    [Fact]
    public void Returning_one_off_is_one_change_not_variable_and_not_in_the_expected_amount()
    {
        var s = Single(Monthly([32000, 32000, 32000, 40000, 32000, 32000]), Start.AddMonths(5));
        Assert.False(s.AmountVariable);
        Assert.Equal(32000m, s.ExpectedAmount);
        Assert.Null(s.PreviousAmount);
    }

    [Fact]
    public void Returning_outlier_is_left_out_of_a_variable_items_expected_and_forecast()
    {
        // 2500 bir kez sapıp 1550 ile 1500'e döner: aykırı değer; kalem yine değişken (diğer değişimler).
        var s = Single(Monthly([1000, 1300, 1700, 1500, 2500, 1550], (d, a) => Tx(d, a, "elektrik",
            islTur: "KURUM_FATURA_ODEMESI", category: Elektrik)), Start.AddMonths(5));
        Assert.True(s.AmountVariable);
        Assert.Equal((1550m, 1700m), (s.ExpectedAmount, s.ForecastAmount)); // son 3 aykırısız: 1700, 1500, 1550
    }

    // ---------------------------------------------------------------- kişi transferi

    [Fact]
    public void Rent_by_purpose_word_without_islAmc_is_rent()
    {
        // Zeynep: kişiye FAST, islAmc 99, amaç sözcüğünden kira.
        var s = Single(Monthly(Repeat(18000, 6), (d, a) => Tx(d, a, "cp:SELIM DEMIR:B", islTur: "FAST", islAmc: "99", category: Kira, person: true)),
            Start.AddMonths(5));
        Assert.Equal((RecurringTypes.Rent, "pattern"), (s.Type, s.Source));
    }

    [Fact]
    public void Irregular_person_transfers_are_not_recurring()
    {
        var d0 = Start;
        RecurringTx P(DateOnly d) => Tx(d, 500, "cp:ALI VELI:B", islTur: "FAST", islAmc: "99", category: CategoryCatalog.IdOf("transfer-giden"), person: true);
        Assert.Empty(RecurringDetector.Detect([P(d0), P(d0.AddDays(12)), P(d0.AddDays(52)), P(d0.AddDays(127))], d0.AddDays(130), O));
    }

    [Fact]
    public void Person_transfer_needs_three_and_weekly_or_monthly_period()
    {
        RecurringTx P(int days) => Tx(Start.AddDays(days), 1000, "cp:AYSE KAYA:B", islTur: "FAST", islAmc: "07",
            category: CategoryCatalog.IdOf("transfer-giden"), person: true);
        Assert.Empty(RecurringDetector.Detect([P(0), P(30)], Start.AddDays(35), O)); // 2 işlem yetmez
        Assert.Empty(RecurringDetector.Detect([P(0), P(14), P(28), P(42)], Start.AddDays(45), O)); // 14 gün: yalnız 7/30
        Assert.Equal(RecurringTypes.TransferOut, Single([P(0), P(7), P(14), P(21)], Start.AddDays(22)).Type);
    }

    [Fact]
    public void Outgoing_own_transfer_is_an_own_transfer_with_person_rules()
    {
        // D19: Zeynep'in Ege → Esnek aktarımı gibi (ayın 2'si, değişen tutar); kişi transferi gibi ≥ 3 işlem, aylık/haftalık bant
        var own = CategoryCatalog.IdOf("kendi-hesaplari-arasi");
        RecurringTx O1(int month, decimal amount) => Tx(Start.AddMonths(month), amount, "cp:ZEYNEP DEMIR:B", islTur: "FAST", islAmc: "99", category: own);
        var s = Single([O1(0, 8_955m), O1(1, 14_780m), O1(2, 11_000m), O1(3, 10_200m)], Start.AddMonths(3).AddDays(2));
        Assert.Equal((RecurringTypes.OwnTransfer, RecurringNames.OwnTransfer, 30, true), (s.Type, s.Name, s.PeriodDays, s.AmountVariable));
        Assert.Empty(RecurringDetector.Detect([O1(0, 11_000m), O1(1, 11_000m)], Start.AddMonths(1).AddDays(2), O)); // 2 işlem yetmez
    }

    // ---------------------------------------------------------------- kredi

    [Fact]
    public void Fixed_loan_installments_are_loan_and_become_inactive_after_the_last()
    {
        var txs = Monthly(Repeat(4250, 12), (d, a) => Tx(d, a, "d:KREDI TAKSIT:B", islTur: "KREDI_ODEMESI", islAmc: "99")).ToList();
        var s = Single(txs, Start.AddMonths(11));
        Assert.Equal((RecurringTypes.Loan, 0.02m, RecurringActivity.Active), (s.Type, s.Tolerance, s.Activity));
        // Son taksitten sonra: beklenen + 1 periyot + 10 gün geçince inactive.
        Assert.Equal(RecurringActivity.Inactive, Single(txs, Start.AddMonths(13).AddDays(11)).Activity);
    }

    // ---------------------------------------------------------------- biten kalem

    [Fact]
    public void Cancelled_subscription_goes_overdue_then_inactive()
    {
        var txs = Enumerable.Range(0, 6).Select(i => Tx(Start.AddMonths(i), 49.99m, "spotify", kind: "card",
            category: CategoryCatalog.IdOf("abonelik"))).ToList();
        var next = Start.AddMonths(6);
        Assert.Equal(RecurringActivity.Active, Single(txs, next.AddDays(10)).Activity);
        Assert.Equal(RecurringActivity.Overdue, Single(txs, next.AddDays(11)).Activity);
        Assert.Equal(RecurringActivity.Overdue, Single(txs, next.AddDays(40)).Activity);
        Assert.Equal(RecurringActivity.Inactive, Single(txs, next.AddDays(41)).Activity);
    }

    [Fact]
    public void Late_rent_within_grace_stays_active_and_late_beyond_grace_is_overdue_until_it_arrives()
    {
        var txs = Monthly(Repeat(32000, 6));
        var next = Start.AddMonths(6);
        // Aylık tolerans 10 gün: 5 gün gecikme active kalır; 12. günde overdue.
        Assert.Equal(RecurringActivity.Active, Single(txs, next.AddDays(5)).Activity);
        Assert.Equal(RecurringActivity.Overdue, Single(txs, next.AddDays(12)).Activity);
        // Kira 12 gün geç geldi: yine active, sonraki beklenen ayın aynı günü (medyan gün).
        var late = txs.Append(Tx(next.AddDays(12), 32000, islTur: "FAST", islAmc: "01", category: Kira)).ToList();
        var s = Single(late, next.AddDays(13));
        Assert.Equal(RecurringActivity.Active, s.Activity);
        Assert.Equal(Start.AddMonths(7), s.NextExpectedDate);
    }

    [Fact]
    public void Missing_salary_is_overdue_and_leaves_the_forecast_but_overdue_expense_stays()
    {
        var salary = Monthly(Repeat(85000, 6), (d, a) => Tx(d, a, "cp:DORUK:A", "A", islTur: "EFT", islAmc: "05",
            category: CategoryCatalog.IdOf("maas")));
        var s = Single(salary, Start.AddMonths(6).AddDays(15));
        Assert.Equal((RecurringTypes.Salary, RecurringActivity.Overdue), (s.Type, s.Activity));
        Assert.False(RecurringForecast.Includes(Item(s)));
        var rent = Single(Monthly(Repeat(32000, 6)), Start.AddMonths(6).AddDays(15));
        Assert.True(RecurringForecast.Includes(Item(rent)));
        Assert.False(RecurringForecast.Includes(Item(Single(Monthly(Repeat(32000, 6)), Start.AddMonths(8)))));
    }

    [Fact]
    public void Yearly_insurance_twenty_days_late_is_not_inactive()
    {
        var txs = Enumerable.Range(0, 3).Select(i => Tx(Start.AddYears(i), 12000, "d:KASKO POLICESI:B", islTur: "SIGORTA_ODEMESI")).ToList();
        var s = Single(txs, Start.AddYears(3).AddDays(20));
        Assert.Equal(365, s.PeriodDays);
        Assert.Equal(RecurringActivity.Active, s.Activity); // yıllık tolerans 30 gün
        Assert.Equal(RecurringActivity.Overdue, Single(txs, Start.AddYears(3).AddDays(31)).Activity);
    }

    [Fact]
    public void Inactive_item_returns_when_seen_again()
    {
        var txs = Monthly(Repeat(32000, 4)).ToList();
        Assert.Equal(RecurringActivity.Inactive, Single(txs, Start.AddMonths(6)).Activity);
        txs.Add(Tx(Start.AddMonths(6), 32000, islTur: "FAST", islAmc: "01", category: Kira));
        txs.Add(Tx(Start.AddMonths(7), 32000, islTur: "FAST", islAmc: "01", category: Kira));
        Assert.Equal(RecurringActivity.Active, Single(txs, Start.AddMonths(7).AddDays(1)).Activity);
    }

    [Fact]
    public void Manual_item_is_never_automatically_inactive()
    {
        Assert.Equal(RecurringActivity.Overdue, RecurringDetector.ActivityOf(Start, 30, Start.AddDays(200), O, manual: true));
        Assert.Equal(RecurringActivity.Inactive, RecurringDetector.ActivityOf(Start, 30, Start.AddDays(200), O));
    }

    // ---------------------------------------------------------------- desenden

    [Fact]
    public void Card_monthly_fixed_amount_without_category_is_subscription_but_random_shopping_is_not()
    {
        var gym = Enumerable.Range(0, 5).Select(i => Tx(Start.AddMonths(i), 750m, "d:ZQX SPOR:B", kind: "card")).ToList();
        Assert.Equal(RecurringTypes.Subscription, Single(gym, Start.AddMonths(4)).Type);

        decimal[] spent = [412, 87, 1290, 230, 655, 140];
        var shop = spent.Select((a, i) => Tx(Start.AddMonths(i), a, "d:ZQX MARKET:B", kind: "card")).ToList();
        Assert.Empty(RecurringDetector.Detect(shop, Start.AddMonths(6), O));
    }

    [Fact]
    public void Two_payments_are_enough_only_with_a_purpose_code()
    {
        Assert.Equal(RecurringTypes.Rent, Single(Monthly([32000, 32000]), Start.AddMonths(1)).Type);
        Assert.Empty(RecurringDetector.Detect(
            Monthly([750, 750], (d, a) => Tx(d, a, "d:ZQX SPOR:B", kind: "card")), Start.AddMonths(1), O));
    }

    private static RecurringItem Item(RecurringSeries s) => new()
    {
        Type = s.Type, Name = s.Name, Status = RecurringStatus.Suggested, Source = s.Source, Direction = s.Direction,
        Activity = s.Activity, ExpectedAmount = s.ExpectedAmount, ForecastAmount = s.ForecastAmount,
    };
}
