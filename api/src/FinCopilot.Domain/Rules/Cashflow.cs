using System.Globalization;

namespace FinCopilot.Domain.Rules;

// ---------------------------------------------------------------- kart harcaması tahmini

/// <param name="Date">Harcamanın sayıldığı gün (iadede orijinalin günü).</param>
/// <param name="Amount">Harcama artı, orijinaline bağlı iade eksi.</param>
public sealed record CardSpend(DateOnly Date, decimal Amount);

/// <param name="Months">Hesaba giren 30 günlük pencere sayısı (en çok 3).</param>
/// <param name="Excluded">Tek seferlik büyük alışveriş diye dışarıda bırakılan işlem sayısı.</param>
public sealed record CardSpendEstimate(decimal Monthly, decimal Daily, int Months, int Excluded, string? Note);

/// <summary>
/// Kartın aylık taksit dışı harcama tahmini (İP5-5, 23.12.2026): son üç 30 günlük pencerenin (bugün hariç) iadesi düşülmüş
/// harcama toplamlarının medyanı. Aylık medyanın 3 katından büyük tek işlem tek seferlik sayılır, girmez. Veri başlangıcından
/// önceki pencere sayılmaz; hiç pencere yoksa 0 ve not.
/// </summary>
public static class CardSpendEstimator
{
    public const int Window = 30, Windows = 3;
    public const decimal OneOffFactor = 3m;

    public static CardSpendEstimate Estimate(IReadOnlyList<CardSpend> rows, DateOnly today, DateOnly? dataStart)
    {
        var windows = Enumerable.Range(0, Windows)
            .Select(k => (From: today.AddDays(-Window * (k + 1)), To: today.AddDays(-Window * k)))
            .Where(w => dataStart is { } s && w.From >= s)
            .ToList();
        if (windows.Count == 0)
            return new CardSpendEstimate(0, 0, 0, 0, "Kart harcaması tahmini için yeterli geçmiş yok (30 günden az); 0 alındı.");

        decimal Median(Func<CardSpend, bool> keep)
        {
            var totals = windows.Select(w => Math.Max(0, rows.Where(r => r.Date >= w.From && r.Date < w.To && keep(r)).Sum(r => r.Amount)))
                .OrderBy(x => x).ToList();
            var n = totals.Count;
            return n % 2 == 1 ? totals[n / 2] : (totals[n / 2 - 1] + totals[n / 2]) / 2;
        }

        var first = Median(_ => true);
        var limit = first * OneOffFactor;
        var inWindows = rows.Where(r => windows.Any(w => r.Date >= w.From && r.Date < w.To)).ToList();
        var excluded = first > 0 ? inWindows.Count(r => r.Amount > limit) : 0;
        var monthly = Money(excluded > 0 ? Median(r => r.Amount <= limit) : first);
        var note = windows.Count < Windows
            ? $"Kart harcaması tahmini {windows.Count} aylık veriden (3 aydan az)."
            : null;
        return new CardSpendEstimate(monthly, Money(monthly / Window), windows.Count, excluded, note);
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

// ---------------------------------------------------------------- kart ekstresi tahmini

/// <param name="ClosedRemaining">Kesinleşmiş son ekstrenin kalan borcu.</param>
/// <param name="ClosedDue">Kesinleşmiş ekstrenin son ödeme günü (geçtiyse ödenmemiş kısım bugün).</param>
/// <param name="OpenKnown">Açık dönemin bilinen kısmı: dönem içi hareket + bekleyen provizyon + bu dönemin taksitleri.</param>
/// <param name="OpenKnownToday">Bilinen kısmın bugünkü harcaması (günlük limit gün başına göre hesaplanır).</param>
/// <param name="FutureInstallments">Dönem değeri (1 = açık dönemden sonraki kesim) → o döneme düşen taksit toplamı.</param>
public sealed record CardForecastInput(
    Guid CardId, string Name, string BankName, Guid? PayerAccountId, decimal ClosedRemaining, DateOnly? ClosedDue,
    DateOnly NextStatement, DateOnly NextDue, decimal OpenKnown, decimal OpenKnownToday, bool CutoffInclusive,
    IReadOnlyDictionary<int, decimal> FutureInstallments, CardSpendEstimate Spend);

/// <param name="Period">-1 kesinleşmiş ekstre, 0 açık dönem, k sonraki dönemler.</param>
/// <param name="Known">Kesin bilinen kısım (ekstre, dönem içi, taksit); günlük limitte yalnız bu ayrılır.</param>
/// <param name="Estimated">Ortalama kart harcamasından tahmin.</param>
public sealed record CardDue(
    Guid CardId, string Name, Guid? PayerAccountId, int Period, DateOnly Statement, DateOnly Due, decimal Known, decimal KnownToday,
    decimal Estimated, string Text)
{
    public decimal Total => Known + Estimated;
}

/// <summary>
/// Kartın gelecekteki son ödemeleri (İP5-5): ekstre tam ödenir varsayılır (temkinli). Kesinleşmiş ekstrenin kalan borcu kendi
/// son ödemesinde; açık dönem = bilinen + kesime kadar kalan gün × günlük tahmin (kesim günü bu döneme, ayara göre); sonraki
/// dönemler = o döneme düşen taksitler + aylık tahmin.
/// </summary>
public static class CardForecaster
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static List<CardDue> Dues(CardForecastInput c, DateOnly today, DateOnly until)
    {
        var dues = new List<CardDue>();
        if (c.ClosedRemaining > 0 && c.ClosedDue is { } cd)
        {
            var due = cd < today ? today : cd;
            if (due <= until)
                dues.Add(new CardDue(c.CardId, c.Name, c.PayerAccountId, -1, c.NextStatement.AddMonths(-1), due, c.ClosedRemaining, 0, 0,
                    string.Format(Tr, "{0}: kesinleşmiş ekstrenin kalan borcu {1:N2} TL{2}", c.Name, c.ClosedRemaining,
                        cd < today ? " (son ödeme geçti, bugün)" : "")));
        }

        var gap = c.NextDue.DayNumber - c.NextStatement.DayNumber;
        var day = c.NextStatement.Day;
        for (var k = 0; k < 400; k++)
        {
            var statement = k == 0 ? c.NextStatement : CardRecommender.AddMonths(c.NextStatement, k, day);
            var dueDate = statement.AddDays(gap);
            if (dueDate > until) break;
            var installments = k == 0 ? 0 : c.FutureInstallments.GetValueOrDefault(k);
            string text;
            decimal known, estimated;
            if (k == 0)
            {
                var days = Math.Max(0, statement.DayNumber - today.DayNumber - (c.CutoffInclusive ? 0 : 1));
                (known, estimated) = (Math.Max(0, c.OpenKnown), Money(days * c.Spend.Daily));
                text = string.Format(Tr, "{0}: bilinen {1:N2} TL + tahmini {2:N2} TL ({3} gün × {4:N2} TL)", c.Name, known, estimated, days, c.Spend.Daily);
            }
            else
            {
                (known, estimated) = (installments, c.Spend.Monthly);
                text = string.Format(Tr, "{0}: taksitler {1:N2} TL + tahmini {2:N2} TL (aylık kart harcaması medyanı)", c.Name, known, estimated);
            }
            if (known + estimated > 0)
                dues.Add(new CardDue(c.CardId, c.Name, c.PayerAccountId, k, statement, dueDate, known, k == 0 ? c.OpenKnownToday : 0, estimated, text));
        }
        return dues;
    }

    /// <summary>Tarihteki harcamanın girdiği dönem (0 = açık) ve son ödemesi.</summary>
    public static (int Period, DateOnly Due) PeriodOf(DateOnly nextStatement, DateOnly nextDue, bool cutoffInclusive, DateOnly date)
    {
        var gap = nextDue.DayNumber - nextStatement.DayNumber;
        var statement = nextStatement;
        var k = 0;
        while (cutoffInclusive ? date > statement : date >= statement)
            statement = CardRecommender.AddMonths(nextStatement, ++k, nextStatement.Day);
        return (k, statement.AddDays(gap));
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

// ---------------------------------------------------------------- nakit akışı

/// <param name="HasKmh">Hesapta KMH (kredili mevduat) var: eksiye düşebilir, faiz işler. Yoksa eksi = ödeme başarısız olabilir.</param>
/// <param name="VariableDaily">Hesabın değişken harcamasının günlük ortalaması (K11).</param>
public sealed record CashAccount(Guid Id, string Name, string BankName, string HhsKod, decimal Balance, bool HasKmh, decimal VariableDaily);

/// <param name="AccountId">Null: hesabı bilinmiyor ("dağıtılmamış").</param>
/// <param name="Amount">Gelir artı, gider eksi.</param>
/// <param name="Kind"><c>income</c>, <c>expense</c>, <c>card</c>, <c>simulated</c>.</param>
/// <param name="SourceId">Düzenli kalem ya da kart kimliği.</param>
/// <param name="SourceType">Düzenli kalemde tipi (loan, rent…), kartta <c>card</c>.</param>
public sealed record CashEvent(DateOnly Date, Guid? AccountId, decimal Amount, string Kind, string Label, decimal Estimated = 0,
    Guid? SourceId = null, string? SourceType = null);

public sealed record CashflowInput(
    DateOnly Today, DateOnly Until, IReadOnlyList<CashAccount> Accounts, IReadOnlyList<CashEvent> Events, decimal SafetyBuffer,
    FinancialParameters Parameters);

/// <summary>Günün sonundaki beklenen bakiyeler; <see cref="Total"/> = hesaplar + <see cref="Unattributed"/>.</summary>
public sealed record CashDay(DateOnly Date, decimal Total, decimal Unattributed, IReadOnlyDictionary<Guid, decimal> Accounts);

/// <param name="Kind"><c>kmh_risk</c> (KMH'li hesap eksiye düşüyor, faiz işler) ya da <c>payment_failure</c> (KMH yok).</param>
public sealed record AccountRisk(
    Guid AccountId, string Name, string BankName, string Kind, DateOnly FirstNegative, decimal Lowest, DateOnly LowestDate,
    decimal KmhInterest, IReadOnlyList<CashEvent> Triggers, string Text);

/// <summary>Hesap eksiye düşmeden önce başka hesaptan aktarım (İP5-4 mantığı: tampon toplamdan bir kez, önce aynı banka).</summary>
public sealed record PreventiveTransfer(
    Guid AccountId, string AccountName, DateOnly Before, decimal Needed, decimal Amount, decimal Shortfall, IReadOnlyList<PaymentStep> Steps,
    string Text);

public sealed record CashflowResult(
    IReadOnlyList<CashDay> Days, decimal Lowest, DateOnly LowestDate, DateOnly? FirstNegative, IReadOnlyList<AccountRisk> Risks,
    IReadOnlyList<PreventiveTransfer> Transfers);

/// <summary>
/// Günlük bakiye projeksiyonu (İP5-5): bugün = güncel bakiye + bugünkü olaylar; değişken harcama yarından itibaren her gün
/// hesabın günlük ortalaması. Hesabı bilinmeyen olay "dağıtılmamış" satırına; toplam = hesaplar + dağıtılmamış.
/// </summary>
public static class CashflowProjector
{
    /// <summary>
    /// ÖHVPS yalnız kullanılan KMH tutarını (kulKrdTtr) veriyor, limiti vermiyor: faiz "limit yeterse" diye yazılır
    /// (para çizgisi, uyarı ve yükümlülük notu aynı cümle).
    /// </summary>
    public static string KmhLimitText(decimal interest) =>
        string.Format(Tr, "KMH limitin yeterse tahmini faiz {0:N2} TL; yetmezse ödeme gerçekleşmeyebilir.", interest);

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static CashflowResult Project(CashflowInput i)
    {
        var balances = i.Accounts.ToDictionary(a => a.Id, a => a.Balance);
        decimal unattributed = 0;
        var byDay = i.Events.Where(e => e.Date >= i.Today && e.Date <= i.Until).ToLookup(e => e.Date);
        var days = new List<CashDay>();
        for (var d = i.Today; d <= i.Until; d = d.AddDays(1))
        {
            if (d > i.Today)
                foreach (var a in i.Accounts) balances[a.Id] -= a.VariableDaily;
            foreach (var e in byDay[d])
                if (e.AccountId is { } id && balances.ContainsKey(id)) balances[id] += e.Amount;
                else unattributed += e.Amount;
            var snapshot = balances.ToDictionary(kv => kv.Key, kv => Money(kv.Value));
            days.Add(new CashDay(d, Money(snapshot.Values.Sum() + unattributed), Money(unattributed), snapshot));
        }

        var lowest = days.MinBy(x => x.Total)!;
        var firstNegative = days.FirstOrDefault(x => x.Total < 0)?.Date;

        var risks = new List<AccountRisk>();
        foreach (var a in i.Accounts)
        {
            var neg = days.FirstOrDefault(x => x.Accounts[a.Id] < 0);
            if (neg is null) continue;
            var low = days.MinBy(x => x.Accounts[a.Id])!;
            var eod = days.ToDictionary(x => x.Date, x => x.Accounts[a.Id]);
            var triggers = byDay[neg.Date].Where(e => e.AccountId == a.Id && e.Amount < 0).ToList();
            var cause = triggers.Count == 0 ? "" : " (" + string.Join(", ", triggers.Select(t => t.Label)) + ")";
            if (a.HasKmh)
            {
                var interest = KmhCalculator.Estimate(eod, i.Today, i.Until, i.Parameters).Total;
                risks.Add(new AccountRisk(a.Id, a.Name, a.BankName, "kmh_risk", neg.Date, low.Accounts[a.Id], low.Date, interest, triggers,
                    string.Format(Tr, "{0} {1:dd.MM.yyyy} tarihinde eksiye düşüyor{2}; en düşük {3:N2} TL ({4:dd.MM.yyyy}). {5}",
                        a.Name, neg.Date, cause, low.Accounts[a.Id], low.Date, KmhLimitText(interest))));
            }
            else
                risks.Add(new AccountRisk(a.Id, a.Name, a.BankName, "payment_failure", neg.Date, low.Accounts[a.Id], low.Date, 0, triggers,
                    string.Format(Tr, "{0} hesabında {1:dd.MM.yyyy} tarihinde bakiye yetmiyor{2}; KMH olmadığı için ödeme başarısız olabilir (otomatik ödeme/fatura talimatı).",
                        a.Name, neg.Date, cause)));
        }

        return new CashflowResult(days, lowest.Total, lowest.Date, firstNegative, risks, Transfers(i, days, risks));
    }

    /// <summary>Toplam artıdayken eksiye düşen hesaba, eksiye düşmeyen hesapların ufuk boyunca en düşük bakiyesinden aktarım.</summary>
    private static List<PreventiveTransfer> Transfers(CashflowInput i, List<CashDay> days, List<AccountRisk> risks)
    {
        var result = new List<PreventiveTransfer>();
        var risky = risks.Select(r => r.AccountId).ToHashSet();
        var free = i.Accounts.Where(a => !risky.Contains(a.Id))
            .ToDictionary(a => a.Id, a => Math.Max(0, days.Min(x => x.Accounts[a.Id])));
        foreach (var r in risks.OrderBy(r => r.FirstNegative))
        {
            if (days.First(x => x.Date == r.FirstNegative).Total < 0) continue;
            var target = i.Accounts.First(a => a.Id == r.AccountId);
            var needed = Money(-r.Lowest);
            // Tampon kaynakların toplamından bir kez ayrılır (en büyükten başlayarak); her aktarımda güncel fazladan yeniden düşülür.
            var caps = new List<(CashAccount Account, decimal Free)>();
            var reserve = i.SafetyBuffer;
            foreach (var (id, f) in free.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value))
            {
                var take = Math.Min(reserve, f);
                reserve -= take;
                if (f - take > 0) caps.Add((i.Accounts.First(a => a.Id == id), f - take));
            }
            var amount = Money(Math.Min(needed, caps.Sum(c => c.Free)));
            if (amount <= 0) continue;
            var single = caps.Where(c => c.Free >= amount)
                .OrderByDescending(c => c.Account.HhsKod == target.HhsKod).ThenByDescending(c => c.Free)
                .Select(c => ((CashAccount, decimal)?)c).FirstOrDefault();
            var order = single is { } one ? [one] : caps;
            var steps = new List<PaymentStep>();
            var left = amount;
            foreach (var (a, f) in order)
            {
                if (left <= 0) break;
                var x = Money(Math.Min(f, left));
                left -= x;
                free[a.Id] -= x;
                var fast = a.HhsKod != target.HhsKod;
                steps.Add(new PaymentStep(a.Id, a.Name, a.BankName, x, fast, fast
                    ? string.Format(Tr, "{0:dd.MM.yyyy} tarihinden önce {1} {2} hesabından {3:N2} TL'yi FAST ile {4} {5} hesabına aktar.",
                        r.FirstNegative, a.BankName, a.Name, x, target.BankName, target.Name)
                    : string.Format(Tr, "{0:dd.MM.yyyy} tarihinden önce {1} hesabından {2:N2} TL'yi {3} hesabına aktar.", r.FirstNegative, a.Name, x, target.Name)));
            }
            var shortfall = Money(needed - amount);
            var text = string.Format(Tr, "{0} {1:dd.MM.yyyy} tarihinde eksiye düşmesin diye {2:N2} TL aktar.", target.Name, r.FirstNegative, amount)
                       + (shortfall > 0 ? string.Format(Tr, " Kalan {0:N2} TL için başka hesapta fazla yok.", shortfall) : "");
            result.Add(new PreventiveTransfer(target.Id, target.Name, r.FirstNegative, needed, amount, shortfall, steps, text));
        }
        return result;
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

// ---------------------------------------------------------------- maaş günü ve günlük limit

/// <param name="Type">Düzenli kalem tipi (<c>salary</c>, <c>transfer_in</c>…).</param>
/// <param name="Activity"><c>active</c>, <c>overdue</c>, <c>inactive</c>.</param>
public sealed record IncomeItem(string Type, string Activity, int PeriodDays, DateOnly NextExpected, decimal Amount, string Name);

/// <param name="Until">Günlük limitin bitişi (dahil değil).</param>
/// <param name="Source"><see cref="PaydaySource"/> değerlerinden biri.</param>
public sealed record Payday(DateOnly Until, string Source, string Text);

/// <summary>Günlük limitin bitişinin kaynağı (<c>SafeToSpendDto.paydaySource</c>).</summary>
public static class PaydaySource
{
    public const string Setting = "setting", Salary = "salary", TransferIn = "transfer_in", Rolling30 = "rolling_30";
}

/// <summary>
/// Maaş günü (K12, İP5-5 sırası): kullanıcı ayarı → active maaş kalemi (overdue güvenilmez) → aylık active transfer_in
/// (en büyük) → bugünden itibaren 30 gün (D18; ay sonu ayın son günlerinde ufku birkaç güne indirip yaklaşan ödemeleri
/// gizliyordu). Ayın 31'i kısa ayda ayın son günü.
/// </summary>
public static class PaydayResolver
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Düzenli gelir yokken ufuk (D18): bugün dahil 30 gün; ayrılanlar bu 30 günün bütün bilinen ödemeleri.</summary>
    public const int RollingDays = 30;

    public static Payday Resolve(int? paydayDay, IReadOnlyList<IncomeItem> items, DateOnly today)
    {
        if (paydayDay is >= 1 and <= 31 and { } day)
        {
            var d = CardRecommender.AddMonths(today, 0, day);
            if (d <= today) d = CardRecommender.AddMonths(today, 1, day);
            return new Payday(d, PaydaySource.Setting, string.Format(Tr, "Maaş günü: ayarınızdan, her ayın {0}. günü ({1:dd.MM.yyyy}).", day, d));
        }

        var salary = items.Where(x => x.Type == "salary" && x.Activity == "active").OrderBy(x => NextAfter(x, today)).FirstOrDefault();
        if (salary is not null)
        {
            var d = NextAfter(salary, today);
            return new Payday(d, PaydaySource.Salary, string.Format(Tr, "Maaş günü: maaş kaleminden ({0:dd.MM.yyyy}).", d));
        }

        var transfer = items.Where(x => x.Type == "transfer_in" && x.Activity == "active" && x.PeriodDays == 30)
            .OrderByDescending(x => x.Amount).FirstOrDefault();
        if (transfer is not null)
        {
            var d = NextAfter(transfer, today);
            return new Payday(d, PaydaySource.TransferIn, string.Format(Tr, "Maaş günü: {0} kaleminden, her ayın {1}. günü ({2:dd.MM.yyyy}).",
                transfer.Name, transfer.NextExpected.Day, d));
        }

        var until = today.AddDays(RollingDays);
        return new Payday(until, PaydaySource.Rolling30, string.Format(Tr,
            "Düzenli gelir bulunamadı; önümüzdeki {0} gün ({1:dd.MM.yyyy} dahil) için hesaplandı.", RollingDays, until.AddDays(-1)));
    }

    /// <summary>Kalemin bugünden sonraki ilk beklenen günü (bugün beklenen ama gelmemiş gelir sayılmaz).</summary>
    public static DateOnly NextAfter(IncomeItem x, DateOnly today)
    {
        var day = x.NextExpected.Day;
        for (var k = 0; k < 2000; k++)
        {
            var d = x.PeriodDays switch
            {
                30 => CardRecommender.AddMonths(x.NextExpected, k, day),
                90 => CardRecommender.AddMonths(x.NextExpected, 3 * k, day),
                365 => x.NextExpected.AddYears(k),
                _ => x.NextExpected.AddDays(Math.Max(1, x.PeriodDays) * k),
            };
            if (d > today) return d;
        }
        return today.AddDays(1);
    }
}

/// <param name="Reserved">Maaşa kadar ayrılanlar (düzenli giderler + son ödemesi maaştan önce gelen kartların bilinen tutarları).</param>
/// <param name="Deficit">Sonuç negatifse bütçe açığı (artı tutar).</param>
public sealed record SafeToSpend(
    DateOnly Until, int Days, decimal CashStartOfDay, decimal Reserved, decimal SafetyBuffer, decimal DailyLimit, decimal SpentToday,
    decimal RemainingToday, decimal Deficit, string Explanation);

/// <summary>
/// Günlük harcama limiti (İP5-5): (gün başındaki nakit, KMH limiti hariç − maaşa kadar ayrılanlar − tampon) ÷ kalan gün (bugün dahil,
/// maaş günü hariç). Kart tahmini ayrılmaz (limit zaten harcama içindir); son ödemesi maaştan sonraki kart borcu maaştan ödenir.
/// </summary>
public static class SafeToSpendCalculator
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static SafeToSpend Compute(DateOnly today, Payday payday, decimal cashStartOfDay, decimal reserved, decimal buffer, decimal spentToday)
    {
        var days = Math.Max(1, payday.Until.DayNumber - today.DayNumber);
        var free = cashStartOfDay - reserved - buffer;
        var limit = free > 0 ? Math.Round(free / days, 2, MidpointRounding.ToZero) : 0;
        var deficit = free < 0 ? Math.Round(-free, 2, MidpointRounding.AwayFromZero) : 0;
        var remaining = Math.Max(0, limit - spentToday);
        var text = string.Format(Tr, "{0} Gün başı nakit {1:N2} TL − ayrılan {2:N2} TL − tampon {3:N2} TL, {4} güne bölündü.",
            payday.Text, cashStartOfDay, reserved, buffer, days);
        // Açık iki türlü: ayrılan ödemeler gün başı nakdi aşıyor, ya da ödemeler karşılanıyor ama tampon tam ayrılamıyor.
        if (deficit > 0)
            text += reserved > cashStartOfDay
                ? string.Format(Tr, " Bütçe açığı {0:N2} TL (güvenlik payı dahil): ayrılan ödemeler gün başı nakdi aşıyor.", deficit)
                : string.Format(Tr, " Ayrılan ödemeler gün başı nakitle karşılanıyor, ama güvenlik payından {0:N2} TL eksik kalıyor.", deficit);
        return new SafeToSpend(payday.Until, days, cashStartOfDay, reserved, buffer, limit, spentToday, remaining, deficit, text);
    }
}
