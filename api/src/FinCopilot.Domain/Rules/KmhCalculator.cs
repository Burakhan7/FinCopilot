using System.Globalization;

namespace FinCopilot.Domain.Rules;

/// <summary>Hesap hareketi (bakiyeye işaretli etkisi). <paramref name="IsAccrual"/>: bankanın KMH faiz/vergi tahakkuku (gün kapanışından sonra işlenir).</summary>
public sealed record BalanceMove(Guid Id, DateTimeOffset At, decimal Signed, bool IsAccrual = false);

/// <summary>Bankadan alınmış anlık bakiye görüntüsü (<c>balance_snapshots</c>).</summary>
public sealed record BalanceCheckpoint(DateTimeOffset At, decimal Balance);

/// <summary>Kontrol noktası karşılaştırması: geriye kurulan bakiye ile bankanın bakiyesi.</summary>
public sealed record CheckpointResult(BalanceCheckpoint Checkpoint, decimal Rebuilt, decimal Difference);

/// <summary>Bir faiz döneminin tahmini (K10).</summary>
/// <param name="NegativeSum">Gün sonu eksi bakiyelerin toplamı (TL·gün).</param>
/// <param name="Approximate">Dönemde kontrol noktası uyuşmazlığı var (eksik hareket olabilir).</param>
public sealed record KmhPeriodEstimate(
    DateOnly From, DateOnly To, int NegativeDays, decimal AverageNegative, decimal NegativeSum, decimal MonthlyRate,
    decimal Interest, decimal Taxes, decimal Total, bool Approximate);

/// <summary>
/// KMH kullanımı ve faiz tahmini (İP5-4, kararlar 22.12.2026). Gün sonu bakiyeleri en son bakiye görüntüsünden geriye, hareketlerin
/// işlem zamanıyla (TR saati) kurulur; bankanın faiz tahakkuk satırı işlendiği günün kapanışına girmez. Faiz = Σ gün sonu eksi
/// bakiye × aylık oran / 30; BSMV ve KKDF faiz tutarı üzerinden (K10). Aylık oran / 30 sadeleştirmesi bankanın yöntemiyle
/// aynı olmayabilir (doğrulanmalı).
/// </summary>
public static class KmhCalculator
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    public static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

    /// <summary>Kontrol noktasında kabul edilen en büyük fark (TL).</summary>
    public const decimal CheckpointTolerance = 1m;

    public static DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.ToOffset(TurkeyOffset).DateTime);

    public static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TurkeyOffset);

    /// <summary>Tahakkuk satırı günün kapanışından sonra sayılır: etkin zamanı ertesi günün başı.</summary>
    private static DateTimeOffset Effective(BalanceMove m) => m.IsAccrual ? StartOf(DayOf(m.At).AddDays(1)) : m.At;

    /// <summary><paramref name="at"/> anındaki bakiye (o ana kadar işlenen hareketler dahil).</summary>
    public static decimal BalanceAt(decimal anchor, DateTimeOffset anchorAt, IReadOnlyList<BalanceMove> moves, DateTimeOffset at)
    {
        var balance = anchor;
        foreach (var m in moves)
        {
            var t = Effective(m);
            if (t > at && t <= anchorAt) balance -= m.Signed;      // görüntüden önce, istenen andan sonra: geri al
            else if (t <= at && t > anchorAt) balance += m.Signed; // görüntüden sonra, istenen andan önce: ekle
        }
        return balance;
    }

    /// <summary>[from, to] günlerinin gün sonu bakiyesi (bugün için şimdiye kadarki).</summary>
    public static SortedDictionary<DateOnly, decimal> EndOfDay(
        decimal anchor, DateTimeOffset anchorAt, IReadOnlyList<BalanceMove> moves, DateOnly from, DateOnly to)
    {
        var result = new SortedDictionary<DateOnly, decimal>();
        // Sondan başa tek geçiş: gün sonu(d) = gün sonu(d+1) − (d+1 gününün hareketleri).
        var byDay = moves.GroupBy(m => DayOf(Effective(m))).ToDictionary(g => g.Key, g => g.Sum(m => m.Signed));
        var balance = BalanceAt(anchor, anchorAt, moves, StartOf(to.AddDays(1)).AddTicks(-1));
        for (var d = to; d >= from; d = d.AddDays(-1))
        {
            result[d] = balance;
            balance -= byDay.GetValueOrDefault(d);
        }
        return result;
    }

    /// <summary>Bugünle biten kesintisiz eksi gün serisi (gün sonu bakiyesiyle; bugün eksi değilse 0). Faiz satırı seriyi bölmez.</summary>
    public static int NegativeStreak(IReadOnlyDictionary<DateOnly, decimal> endOfDay, DateOnly today)
    {
        var n = 0;
        for (var d = today; endOfDay.TryGetValue(d, out var b) && b < 0; d = d.AddDays(-1)) n++;
        return n;
    }

    public static IReadOnlyList<CheckpointResult> Check(
        decimal anchor, DateTimeOffset anchorAt, IReadOnlyList<BalanceMove> moves, IEnumerable<BalanceCheckpoint> checkpoints) =>
        checkpoints.Select(c =>
        {
            var rebuilt = BalanceAt(anchor, anchorAt, moves, c.At);
            return new CheckpointResult(c, rebuilt, c.Balance - rebuilt);
        }).ToList();

    public static KmhPeriodEstimate Estimate(
        IReadOnlyDictionary<DateOnly, decimal> endOfDay, DateOnly from, DateOnly to, FinancialParameters p, bool approximate = false)
    {
        decimal sum = 0;
        var days = 0;
        for (var d = from; d <= to; d = d.AddDays(1))
            if (endOfDay.TryGetValue(d, out var b) && b < 0) { sum += -b; days++; }
        var interest = Money(sum * p.KmhRate / 30);
        var taxes = Money(interest * p.KmhBsmv) + Money(interest * p.KmhKkdf);
        return new KmhPeriodEstimate(from, to, days, days == 0 ? 0 : Money(sum / days), sum, p.KmhRate, interest, taxes, interest + taxes, approximate);
    }

    /// <summary>Tutarın <paramref name="days"/> günlük KMH faizi, vergilerle (K10).</summary>
    public static decimal InterestFor(decimal amount, int days, FinancialParameters p)
    {
        if (amount <= 0 || days <= 0) return 0;
        var interest = Money(amount * p.KmhRate * days / 30);
        return interest + Money(interest * p.KmhBsmv) + Money(interest * p.KmhKkdf);
    }

    public static string FormulaNote(FinancialParameters p) => string.Format(Tr,
        "Tahmin: her günün gün sonu eksi bakiyesi × aylık %{0:0.##} / 30; faiz üzerinden %{1:0.##} BSMV ve %{2:0.##} KKDF. " +
        "Bankanın gün sayımı (gün/30 ya da yıllık oran × gün/365) farklı olabilir.",
        p.KmhRate * 100, p.KmhBsmv * 100, p.KmhKkdf * 100);

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}

public static class KmhRescueKind
{
    /// <summary>Başka hesaptan aktarım önerisi.</summary>
    public const string Transfer = "transfer";
    /// <summary>Aktarılabilecek kaynak yok; gelir gününe kadarki faiz bilgisi.</summary>
    public const string WaitIncome = "wait_income";
    /// <summary>Kazanç küçük; öneri gösterilmez.</summary>
    public const string Hidden = "hidden";
}

/// <param name="Debt">KMH borcu (eksi bakiyenin mutlak değeri).</param>
/// <param name="IncomeDate">KMH'deki hesaba sonraki güvenilir gelir (salary / transfer_in, active); yoksa 30 gün ufku.</param>
/// <param name="Sources">KMH'deki hesap dışındaki TRY vadesiz hesaplar; yükümlülükler ufka kadar.</param>
public sealed record KmhRescueInput(
    decimal Debt, string HhsKod, string BankName, string AccountName, DateOnly Today, DateOnly? IncomeDate, decimal IncomeAmount,
    string? IncomeName, decimal SafetyBuffer, decimal UnattributedObligations, IReadOnlyList<SourceAccount> Sources, decimal MinGain);

/// <param name="InterestIfNothing">Hiçbir şey yapılmazsa ufka kadar tahmini faiz (vergilerle).</param>
/// <param name="Gain">Aktarımla önlenen tahmini faiz.</param>
public sealed record KmhRescue(
    string Kind, decimal Transfer, DateOnly Horizon, int Days, bool HorizonAssumed, decimal InterestIfNothing, decimal Gain,
    IReadOnlyList<PaymentStep> Steps, string Explanation);

/// <summary>
/// KMH kurtarma önerisi (İP5-4): ufuk = KMH'deki hesaba sonraki güvenilir gelir, yoksa 30 gün. Kaynak hesabın fazlası = bakiye −
/// ufka kadar o hesaptan çıkacak yükümlülükler; tampon ve hesabı bilinmeyen yükümlülük toplamdan bir kez. Aktarım = min(borç,
/// fazla), en az hesapla (önce aynı banka, sonra en büyük), başka bankadan FAST. Kazanç = aktarılan tutarın ufka kadarki faizi;
/// eşiğin altındaysa gösterilmez. Vadeli hesap ve KMH'deki hesap kaynak olamaz.
/// </summary>
public static class KmhRescuePlanner
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public const int DefaultHorizonDays = 30;

    public static KmhRescue Plan(KmhRescueInput i, FinancialParameters p)
    {
        var assumed = i.IncomeDate is null;
        var horizon = i.IncomeDate ?? i.Today.AddDays(DefaultHorizonDays);
        var days = Math.Max(0, horizon.DayNumber - i.Today.DayNumber);
        var ifNothing = KmhCalculator.InterestFor(i.Debt, days, p);
        var horizonText = assumed
            ? string.Format(Tr, "gelir bulunamadı, 30 gün varsayıldı ({0:dd.MM.yyyy})", horizon)
            : string.Format(Tr, "{0} {1:dd.MM.yyyy} tarihinde bu hesaba gelir", i.IncomeName ?? "gelir", horizon);

        var caps = i.Sources
            .Where(s => s.KmhUsed <= 0 && s.Balance > 0)
            .Select(s => (Account: s, Free: Math.Max(0, s.Balance - s.Obligations)))
            .Where(c => c.Free > 0)
            .ToList();
        var pool = Math.Max(0, caps.Sum(c => c.Free) - i.SafetyBuffer - i.UnattributedObligations);
        var transfer = Money(Math.Min(i.Debt, pool));

        if (transfer <= 0)
            return new KmhRescue(ifNothing < i.MinGain ? KmhRescueKind.Hidden : KmhRescueKind.WaitIncome, 0, horizon, days, assumed, ifNothing, 0, [],
                string.Format(Tr, "Aktarılabilecek fazla olan başka hesap yok. {0}; o güne kadar {1:N2} TL KMH borcunun tahmini faizi {2:N2} TL.",
                    char.ToUpper(horizonText[0], Tr) + horizonText[1..], i.Debt, ifNothing));

        var gain = KmhCalculator.InterestFor(transfer, days, p);
        var steps = Allocate(caps, transfer, i);
        var full = transfer >= i.Debt;
        var text = string.Format(Tr, "{0:N2} TL aktarırsan {1} kapanır; {2}, {3} günlük tahmini {4:N2} TL faizden kurtulursun.",
            transfer, full ? "KMH borcu tamamen" : string.Format(Tr, "{0:N2} TL KMH borcunun bu kısmı", i.Debt), horizonText, days, gain);
        if (!full) text += string.Format(Tr, " Kalan {0:N2} TL için ufka kadar faiz {1:N2} TL.", i.Debt - transfer, ifNothing - gain);
        return new KmhRescue(gain < i.MinGain ? KmhRescueKind.Hidden : KmhRescueKind.Transfer, transfer, horizon, days, assumed, ifNothing, gain, steps, text);
    }

    private static List<PaymentStep> Allocate(List<(SourceAccount Account, decimal Free)> caps, decimal amount, KmhRescueInput i)
    {
        var single = caps.Where(c => c.Free >= amount)
            .OrderByDescending(c => c.Account.HhsKod == i.HhsKod).ThenByDescending(c => c.Free).Select(c => ((SourceAccount, decimal)?)c).FirstOrDefault();
        var order = single is { } one ? [one] : caps.OrderByDescending(c => c.Free).ToList();
        var steps = new List<PaymentStep>();
        var left = amount;
        foreach (var (a, free) in order)
        {
            if (left <= 0) break;
            var x = Math.Min(free, left);
            left -= x;
            var fast = a.HhsKod != i.HhsKod;
            steps.Add(new PaymentStep(a.AccountId, a.Name, a.BankName, x, fast, fast
                ? string.Format(Tr, "{0} {1} hesabından {2:N2} TL'yi FAST ile {3} {4} hesabına aktar.", a.BankName, a.Name, x, i.BankName, i.AccountName)
                : string.Format(Tr, "{0} hesabından {1:N2} TL'yi {2} hesabına aktar.", a.Name, x, i.AccountName)));
        }
        return steps;
    }

    private static decimal Money(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
