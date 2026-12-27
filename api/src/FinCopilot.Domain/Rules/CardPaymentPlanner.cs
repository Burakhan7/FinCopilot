using System.Globalization;
using FinCopilot.Domain.Outputs;

namespace FinCopilot.Domain.Rules;

/// <summary>Son ödemeye kadar hesaba gelmesi beklenen güvenilir gelir (salary / transfer_in, active).</summary>
public sealed record ExpectedIncome(DateOnly Date, decimal Amount, string Name);

/// <summary>Kaynak hesap adayı (TRY, vadesiz).</summary>
/// <param name="Balance">Güncel bakiye (<c>bkyTtr</c>; KMH kullanımında eksi). KMH limiti hiçbir zaman sayılmaz.</param>
/// <param name="KmhUsed">Kullanılan KMH (<c>kulKrdTtr</c>); &gt; 0 ise hesap KMH'de, aday değil (gelir kapatana kadar).</param>
/// <param name="Obligations">Son ödemeye kadar bu hesaptan çıkacak düzenli giderler + bu hesaptan ödenen diğer kartların son ödemeleri.</param>
public sealed record SourceAccount(
    Guid AccountId, string Name, string BankName, string HhsKod, decimal Balance, decimal KmhUsed, decimal Obligations,
    IReadOnlyList<ExpectedIncome> Incomes);

/// <param name="RemainingDebt">Ödenecek tutar (kalan ekstre borcu).</param>
/// <param name="UnattributedObligations">Hesabı bilinmeyen yükümlülükler (elle eklenen gider, ödeme hesabı bilinmeyen kart); tampon gibi toplamdan bir kez düşer.</param>
public sealed record PaymentPlanInput(
    string CardHhsKod, string CardBankName, DateOnly StatementDate, DateOnly NextStatementDate, DateOnly DueDate,
    decimal PeriodDebt, decimal RemainingDebt, decimal RemainingMinPayment, decimal SafetyBuffer, decimal UnattributedObligations,
    IReadOnlyList<SourceAccount> Accounts, DateOnly Today);

/// <param name="Transfer">Hesap kartın bankasında değil: tutar FAST ile aktarılır (ya da başka banka kartı ödemesi).</param>
public sealed record PaymentStep(Guid AccountId, string AccountName, string BankName, decimal Amount, bool Transfer, string Text);

public static class PaymentPlanStatus
{
    /// <summary>Borç yok.</summary>
    public const string Paid = "paid";
    /// <summary>Bugünkü bakiyelerle tamamı ödenir (tek ya da bölünmüş).</summary>
    public const string Full = "full";
    /// <summary>Tamamı, beklenen gelir geldikten sonra ödenir.</summary>
    public const string FullAfterIncome = "full_after_income";
    /// <summary>Tamamı yetmiyor, asgari ve üstü ödenebiliyor.</summary>
    public const string Partial = "partial";
    /// <summary>Asgari bile ödenemiyor.</summary>
    public const string Shortfall = "shortfall";
}

/// <param name="PayFrom">Gelir senaryosunda ödemenin yapılabileceği ilk gün; yoksa bugün.</param>
/// <param name="Severity">Gelir senaryosunda <c>info</c> (uyarıyı bastırmaz), kısmi ödemede <c>warning</c>, asgari yoksa <c>critical</c>.</param>
/// <param name="Interest">Kalan borca tahmini akdi faiz (kısmi ödemede).</param>
/// <param name="LateInterest">Asgarinin ödenemeyen kısmına tahmini gecikme faizi (asgari yoksa).</param>
public sealed record PaymentPlan(
    string Status, string Severity, decimal PayAmount, decimal Shortfall, decimal RemainingAfter, DateOnly PayFrom,
    IReadOnlyList<PaymentStep> Steps, InterestEstimate? Interest, decimal? LateInterest, IReadOnlyList<string> Notes, string Explanation);

/// <summary>
/// Kart ödeme planı (İP5-3, kararlar 22.12.2026). Hesabın kullanılabilir tutarı = bakiye (KMH hariç, eksiyse 0) − son ödemeye kadar
/// o hesaptan çıkacak yükümlülükler; güvenli tampon ve hesabı bilinmeyen yükümlülükler toplamdan bir kez düşer; gelecek gelir
/// bugünkü planda sayılmaz. Önce en az hesapla tam ödeme (önce en büyük; tek hesap yetiyorsa kartın bankasındaki tercih edilir),
/// yetmezse son ödemeden en az 2 gün önce gelecek güvenilir gelirle tam ödeme, o da yetmezse en yüksek kısmi ödeme ve kalan
/// borcun tahmini faizi, asgari bile yoksa eksik tutar ve gecikme faizi tahmini. KMH ve nakit avans hiçbir zaman önerilmez.
/// Değişken harcamalar (K11) İP5-5'e kadar düşülmez; açıklamada yazar.
/// </summary>
public static class CardPaymentPlanner
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Gelir son ödemeden en az bu kadar gün önce gelmeli.</summary>
    public const int IncomeLeadDays = 2;

    public static PaymentPlan Plan(PaymentPlanInput input, FinancialParameters p)
    {
        var notes = new List<string>
        {
            "Değişken harcamalar (market, yemek vb.) henüz düşülmedi; tahmin hazır olunca eklenecek.",
            KmhNote(p),
        };
        if (input.RemainingDebt <= 0)
            return new PaymentPlan(PaymentPlanStatus.Paid, AlertSeverity.Info, 0, 0, 0, input.Today, [], null, null, notes,
                "Bu ekstrenin ödenecek borcu yok.");

        var reserve = input.SafetyBuffer + input.UnattributedObligations;
        if (input.UnattributedObligations > 0)
            notes.Add(string.Format(Tr, "Hangi hesaptan ödeneceği bilinmeyen {0:N2} TL yükümlülük toplamdan düşüldü.", input.UnattributedObligations));

        // 1) Bugünkü bakiyelerle tam ödeme.
        var today = Capacities(input, input.Today);
        if (today.Sum(c => c.Free) - reserve >= input.RemainingDebt)
        {
            var steps = Allocate(today, input.RemainingDebt, input);
            return new PaymentPlan(PaymentPlanStatus.Full, AlertSeverity.Info, input.RemainingDebt, 0, 0, input.Today, steps, null, null, notes,
                string.Format(Tr, "{0:N2} TL borç {1} hesaptan son ödeme günü {2:dd.MM.yyyy}'e kadar ödenebilir; güvenli tampon ({3:N2} TL) korunur.",
                    input.RemainingDebt, steps.Count, input.DueDate, input.SafetyBuffer));
        }

        // 2) Son ödemeden en az 2 gün önce gelecek güvenilir gelirle tam ödeme.
        var lastIncomeDay = input.DueDate.AddDays(-IncomeLeadDays);
        var incomeDays = input.Accounts.SelectMany(a => a.Incomes).Select(i => i.Date)
            .Where(d => d > input.Today && d <= lastIncomeDay).Distinct().Order().ToList();
        foreach (var day in incomeDays)
        {
            var caps = Capacities(input, day);
            if (caps.Sum(c => c.Free) - reserve < input.RemainingDebt) continue;
            var income = input.Accounts.SelectMany(a => a.Incomes).Where(i => i.Date == day).OrderByDescending(i => i.Amount).First();
            var steps = Allocate(caps, input.RemainingDebt, input);
            return new PaymentPlan(PaymentPlanStatus.FullAfterIncome, AlertSeverity.Info, input.RemainingDebt, 0, 0, day, steps, null, null, notes,
                string.Format(Tr, "Bugünkü bakiye yetmiyor. {0} {1:dd.MM.yyyy}'de gelince yeterli; {1:dd.MM.yyyy}–{2:dd.MM.yyyy} arasında öde.",
                    income.Name, day, input.DueDate));
        }

        // 3) Kısmi ödeme ya da asgari eksik: son güvenilir gelirden sonraki en yüksek tutar.
        var payDay = incomeDays.Count > 0 ? incomeDays[^1] : input.Today;
        var best = Capacities(input, payDay);
        var payable = Math.Max(0, Math.Min(input.RemainingDebt, Money(best.Sum(c => c.Free) - reserve)));
        var partialSteps = payable > 0 ? Allocate(best, payable, input) : [];
        var remaining = input.RemainingDebt - payable;
        if (payDay > input.Today)
            notes.Add(string.Format(Tr, "Tutar {0:dd.MM.yyyy}'de beklenen gelir dahil; o günden sonra öde.", payDay));

        if (payable >= input.RemainingMinPayment)
        {
            var interest = CardCycleCalculator.Interest(remaining, input.PeriodDebt, input.StatementDate, input.NextStatementDate, p);
            notes.Add("Asgari ödemeyi yapmak gecikme faizinden ve kayıttan korur.");
            return new PaymentPlan(PaymentPlanStatus.Partial, AlertSeverity.Warning, payable, remaining, remaining, payDay, partialSteps, interest, null, notes,
                string.Format(Tr, "Tamamı yetmiyor: en çok {0:N2} TL ödenebilir (asgari {1:N2} TL). Kalan {2:N2} TL'ye aylık %{3:0.##} akdi faiz, " +
                    "vergilerle tahmini {4:N2} TL bir sonraki ekstreye yansır.",
                    payable, input.RemainingMinPayment, remaining, interest.MonthlyRate * 100, interest.Total));
        }

        var shortfall = input.RemainingMinPayment - payable;
        var lateRate = p.CardLateRate(input.PeriodDebt);
        // Gecikme faizi asgarinin ödenmeyen kısmına, bir sonraki kesime kadar (doğrulanmalı; bkz. README).
        var days = Math.Max(0, input.NextStatementDate.DayNumber - input.DueDate.DayNumber);
        var lateInterest = Money(Money(shortfall * lateRate * days / 30) * p.CardTaxFactor);
        notes.Add("Bankanızla iletişime geçin: asgari ödeme yapılmazsa gecikme faizi işler ve kart kullanıma kapanabilir.");
        return new PaymentPlan(PaymentPlanStatus.Shortfall, AlertSeverity.Critical, payable, shortfall, remaining, payDay, partialSteps, null, lateInterest, notes,
            string.Format(Tr, "Asgari ödeme ({0:N2} TL) bile karşılanamıyor: {1:N2} TL eksik. Eksik kısma aylık %{2:0.##} gecikme faizi, " +
                "vergilerle {3} gün için tahmini {4:N2} TL.",
                input.RemainingMinPayment, shortfall, lateRate * 100, days, lateInterest));
    }

    private sealed record Capacity(SourceAccount Account, decimal Free);

    /// <summary>Verilen gün itibarıyla hesap başına ödemeye ayrılabilecek tutar (gelir o güne kadar geldiyse dahil).</summary>
    private static List<Capacity> Capacities(PaymentPlanInput input, DateOnly asOf) =>
        input.Accounts
            .Select(a =>
            {
                var income = a.Incomes.Where(i => i.Date <= asOf).Sum(i => i.Amount);
                // KMH'deki hesap aday değil; gelir KMH'yi kapatırsa kalanı kullanılabilir.
                var own = a.KmhUsed > 0 && income == 0 ? 0 : Math.Max(0, a.Balance + income);
                return new Capacity(a, Math.Max(0, own - a.Obligations));
            })
            .Where(c => c.Free > 0)
            .ToList();

    /// <summary>En az hesap: tek hesap yetiyorsa kartın bankasındaki (aktarım yok), yoksa en büyük; yetmiyorsa büyükten küçüğe.</summary>
    private static List<PaymentStep> Allocate(List<Capacity> caps, decimal amount, PaymentPlanInput input)
    {
        var single = caps.Where(c => c.Free >= amount)
            .OrderByDescending(c => c.Account.HhsKod == input.CardHhsKod).ThenByDescending(c => c.Free).FirstOrDefault();
        var order = single is not null ? [single] : caps.OrderByDescending(c => c.Free).ToList();
        var steps = new List<PaymentStep>();
        var left = amount;
        foreach (var c in order)
        {
            if (left <= 0) break;
            var pay = Math.Min(c.Free, left);
            left -= pay;
            var transfer = c.Account.HhsKod != input.CardHhsKod;
            steps.Add(new PaymentStep(c.Account.AccountId, c.Account.Name, c.Account.BankName, pay, transfer, transfer
                ? string.Format(Tr, "{0} {1} hesabından {2:N2} TL'yi FAST ile {3}'na aktar (ya da başka banka kartı ödemesiyle öde).",
                    c.Account.BankName, c.Account.Name, pay, input.CardBankName)
                : string.Format(Tr, "{0} {1} hesabından {2:N2} TL öde.", c.Account.BankName, c.Account.Name, pay)));
        }
        return steps;
    }

    private static string KmhNote(FinancialParameters p)
    {
        var tiers = new[] { p.CardInterestTier1, p.CardInterestTier2, p.CardInterestTier3 };
        return string.Format(Tr, "KMH ve nakit avans önerilmez: KMH faizi aylık %{0:0.##} (vergiler hariç), kart akdi faizi %{1:0.##}–{2:0.##}.",
            p.KmhRate * 100, tiers.Min() * 100, tiers.Max() * 100);
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
