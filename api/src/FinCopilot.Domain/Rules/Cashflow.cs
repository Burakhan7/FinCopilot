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

/// <summary>
/// Aktarımda bir hesabın bakiyeleri (S9): bugün, aktarmazsan ve aktarırsan projeksiyonun (seçilen dönemin tahmini) en düşüğü.
/// "Aktarırsan" önerilen aktarımların hepsinin bugün yapıldığı varsayımıyla.
/// </summary>
/// <param name="Role"><c>target</c> (aktarılan hesap) ya da <c>source</c>.</param>
public sealed record TransferBalance(
    Guid AccountId, string Name, string BankName, string Role, decimal Today, decimal LowestWithout, DateOnly LowestWithoutDate,
    decimal LowestWith, DateOnly LowestWithDate);

/// <summary>Hesap eksiye düşmeden önce başka hesaptan aktarım (D20, <see cref="PreventiveTransferRule"/>).</summary>
/// <param name="Before">D günü: hedefin bilinen olaylarla eksiye düştüğü ilk gün; aktarım bundan önce yapılır.</param>
/// <param name="Needed">Eksiyi kapatıp hedefte güvenlik payını bırakmak için gereken (güvenlik payı − D'ye kadar en düşük bakiye).</param>
/// <param name="Amount">Önerilen aktarım (kaynak kapasitesi yetmezse daha az; önce eksi kapatılır, kalan kapasite kadar pay).</param>
/// <param name="Shortfall">Aktarımdan sonra da 0'ın altında kalan kısım (güvenlik payı eksikliği sayılmaz).</param>
/// <param name="Balances">S9: hedef ve kaynakların bugünkü, aktarmazsan ve aktarırsan en düşük bakiyeleri.</param>
public sealed record PreventiveTransfer(
    Guid AccountId, string AccountName, DateOnly Before, decimal Needed, decimal Amount, decimal Shortfall, IReadOnlyList<PaymentStep> Steps,
    string Text, IReadOnlyList<TransferBalance>? Balances = null);

/// <summary>Bilinen olaylarla eksiye düşen hesap (D20) ve aktarımla kurtarılıp kurtarılamadığı.</summary>
/// <param name="Rescued">Önerilen aktarımlarla ufuk içinde 0'ın altında kalan kısım yok.</param>
public sealed record KnownRisk(Guid AccountId, string Name, DateOnly FirstNegative, bool Rescued);

public sealed record CashflowResult(
    IReadOnlyList<CashDay> Days, decimal Lowest, DateOnly LowestDate, DateOnly? FirstNegative, IReadOnlyList<AccountRisk> Risks,
    IReadOnlyList<PreventiveTransfer> Transfers, IReadOnlyList<KnownRisk>? KnownRisks = null);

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

        var plan = PreventiveTransferRule.Plan(i, i.Until);
        var transfers = WithBalances(i, days, plan.Transfers);
        return new CashflowResult(days, lowest.Total, lowest.Date, firstNegative, risks, transfers, plan.KnownRisks);
    }

    /// <summary>S9: aktarımlardaki hesapların bu projeksiyondaki (seçilen dönem) en düşük bakiyeleri, aktarmazsan ve hepsini bugün yaparsan.</summary>
    private static List<PreventiveTransfer> WithBalances(CashflowInput i, List<CashDay> days, IReadOnlyList<PreventiveTransfer> transfers)
    {
        if (transfers.Count == 0) return [];
        var offset = new Dictionary<Guid, decimal>();
        foreach (var t in transfers)
        {
            offset[t.AccountId] = offset.GetValueOrDefault(t.AccountId) + t.Amount;
            foreach (var st in t.Steps) offset[st.AccountId] = offset.GetValueOrDefault(st.AccountId) - st.Amount;
        }
        TransferBalance Of(Guid id, string role)
        {
            var a = i.Accounts.First(x => x.Id == id);
            var without = days.MinBy(d => d.Accounts[id])!;
            var with = days.MinBy(d => d.Accounts[id] + offset.GetValueOrDefault(id))!;
            return new TransferBalance(id, a.Name, a.BankName, role, a.Balance, without.Accounts[id], without.Date,
                Money(with.Accounts[id] + offset.GetValueOrDefault(id)), with.Date);
        }
        return transfers.Select(t => t with
        {
            Balances = [Of(t.AccountId, "target"), .. t.Steps.Select(x => x.AccountId).Distinct().Select(id => Of(id, "source"))],
        }).ToList();
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

// ---------------------------------------------------------------- önleyici aktarım (D20)

/// <summary>
/// Tek aktarım kuralı (D20, 29.12.2026): uyarı, nakit akışı tahmini (30/60/90) ve kart ödeme planı aynı tutarı verir.
/// <list type="bullet">
/// <item>Yalnız bilinen olaylar (düzenli kalemler, kartların kesin tutarı, simülasyon ödemesi); günlük harcama tahmini ve kart tahmini
/// girmez (güvenlik payı onu karşılar).</item>
/// <item>D günü = hedefin bilinen olaylarla eksiye düştüğü ilk gün (ekranın ufku içinde). Tutar = güvenlik payı − bugünden D'ye kadar
/// (D dahil) en düşük bakiye; ufka bağlı değil.</item>
/// <item>Kaynak kapasitesi = bugünden D + <see cref="SourceWindowDays"/> güne kadar bilinen en düşük bakiye − güvenlik payı (seçilen
/// döneme bağlı değil; D'den hemen sonraki kira düşmesin). Aynı kaynaktan birden çok aktarımda kapasite her birinde düşülür.</item>
/// <item>Kapasite yetmezse önce eksi kapatılır (0'a kadar), kalan kapasite kadar pay eklenir; eksik yalnız 0'ın altında kalan kısım.</item>
/// <item>D günü bilinen toplam eksideyse aktarım önerilmez (İP5-5: toplam artıdayken). Aktarımdan sonra hesap ufukta yine eksiye
/// düşüyorsa sonraki D için ayrı aktarım.</item>
/// </list>
/// </summary>
public static class PreventiveTransferRule
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Kaynak kapasitesinin D'den sonraki penceresi (gün). Olaylar en az <c>Until + SourceWindowDays</c>'e kadar verilmeli.</summary>
    public const int SourceWindowDays = 30;

    private const int MaxTransfers = 24;

    /// <summary>Olayın bilinen kısmı: kart olayında tahmin düşülür.</summary>
    public static decimal KnownAmount(CashEvent e) => e.Kind == "card" ? e.Amount + e.Estimated : e.Amount;

    public sealed record Result(IReadOnlyList<PreventiveTransfer> Transfers, IReadOnlyList<KnownRisk> KnownRisks);

    /// <param name="lastRiskDay">D günü en geç bu gün (ekranın ufku).</param>
    /// <param name="targets">Yalnız bu hesaplar hedef olabilir (kart planında kartın bankasındaki hesap); null → hepsi.</param>
    public static Result Plan(CashflowInput i, DateOnly lastRiskDay, IReadOnlySet<Guid>? targets = null)
    {
        var end = lastRiskDay.AddDays(SourceWindowDays);
        var n = end.DayNumber - i.Today.DayNumber + 1;
        if (n <= 0 || i.Accounts.Count == 0) return new([], []);
        var ids = i.Accounts.Select(a => a.Id).ToList();
        var series = ids.ToDictionary(id => id, _ => new decimal[n]);
        var unattributed = new decimal[n];
        var balances = i.Accounts.ToDictionary(a => a.Id, a => a.Balance);
        decimal un = 0;
        var byDay = i.Events.Where(e => e.Date >= i.Today && e.Date <= end).ToLookup(e => e.Date);
        for (var k = 0; k < n; k++)
        {
            foreach (var e in byDay[i.Today.AddDays(k)])
                if (e.AccountId is { } id && balances.ContainsKey(id)) balances[id] += KnownAmount(e);
                else un += KnownAmount(e);
            foreach (var id in ids) series[id][k] = balances[id];
            unattributed[k] = un;
        }

        var lastK = lastRiskDay.DayNumber - i.Today.DayNumber;
        var offset = ids.ToDictionary(id => id, _ => 0m);
        decimal At(Guid id, int k) => series[id][k] + offset[id];
        int? FirstNegative(Guid id, int from = 0)
        {
            for (var k = from; k <= lastK; k++) if (At(id, k) < 0) return k;
            return null;
        }

        var candidates = ids.Where(id => targets is null || targets.Contains(id)).ToList();
        var risks = candidates.Select(id => (Id: id, K: FirstNegative(id))).Where(x => x.K is not null)
            .ToDictionary(x => x.Id, x => x.K!.Value);
        var unrescued = new HashSet<Guid>();
        var transfers = new List<PreventiveTransfer>();
        for (var round = 0; round < MaxTransfers; round++)
        {
            var next = candidates.Where(id => !unrescued.Contains(id)).Select(id => (Id: id, K: FirstNegative(id)))
                .Where(x => x.K is not null).OrderBy(x => x.K).ThenBy(x => ids.IndexOf(x.Id)).FirstOrDefault();
            if (next.K is not { } d) break;
            var target = i.Accounts.First(a => a.Id == next.Id);
            var total = ids.Sum(id => At(id, d)) + unattributed[d];
            if (total < 0) { unrescued.Add(target.Id); continue; }

            var low = Enumerable.Range(0, d + 1).Min(k => At(target.Id, k));
            var toZero = Money(-low);
            var needed = Money(i.SafetyBuffer - low);
            var window = Math.Min(n - 1, d + SourceWindowDays);
            var caps = ids.Where(id => id != target.Id)
                .Select(id => (Account: i.Accounts.First(a => a.Id == id),
                    Free: Money(Math.Max(0, Enumerable.Range(0, window + 1).Min(k => At(id, k)) - i.SafetyBuffer))))
                .Where(c => c.Free > 0).ToList();
            var amount = Money(Math.Min(needed, caps.Sum(c => c.Free)));
            if (amount <= 0) { unrescued.Add(target.Id); continue; }

            var single = caps.Where(c => c.Free >= amount)
                .OrderByDescending(c => c.Account.HhsKod == target.HhsKod).ThenByDescending(c => c.Free)
                .Select(c => ((CashAccount, decimal)?)c).FirstOrDefault();
            var order = single is { } one ? [one] : caps.OrderByDescending(c => c.Free).ToList();
            var steps = new List<PaymentStep>();
            var left = amount;
            var date = i.Today.AddDays(d);
            foreach (var (a, f) in order)
            {
                if (left <= 0) break;
                var x = Money(Math.Min(f, left));
                left -= x;
                offset[a.Id] -= x;
                var fast = a.HhsKod != target.HhsKod;
                steps.Add(new PaymentStep(a.Id, a.Name, a.BankName, x, fast, fast
                    ? string.Format(Tr, "{0:dd.MM.yyyy} tarihinden önce {1} {2} hesabından {3:N2} TL'yi FAST ile {4} {5} hesabına aktar.",
                        date, a.BankName, a.Name, x, target.BankName, target.Name)
                    : string.Format(Tr, "{0:dd.MM.yyyy} tarihinden önce {1} hesabından {2:N2} TL'yi {3} hesabına aktar.", date, a.Name, x, target.Name)));
            }
            offset[target.Id] += amount;
            var shortfall = Money(Math.Max(0, toZero - amount));
            var text = string.Format(Tr, "{0} {1:dd.MM.yyyy} tarihinde eksiye düşmesin diye {2:N2} TL aktar.", target.Name, date, amount)
                       + (shortfall > 0 ? string.Format(Tr, " Kalan {0:N2} TL için başka hesaplarında yeterli para yok.", shortfall) : "");
            transfers.Add(new PreventiveTransfer(target.Id, target.Name, date, needed, amount, shortfall, steps, text));
            if (shortfall > 0) unrescued.Add(target.Id);
        }

        var known = risks.OrderBy(r => r.Value).Select(r =>
        {
            var a = i.Accounts.First(x => x.Id == r.Key);
            return new KnownRisk(a.Id, a.Name, i.Today.AddDays(r.Value), !unrescued.Contains(a.Id) && FirstNegative(a.Id) is null);
        }).ToList();
        return new(transfers, known);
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
