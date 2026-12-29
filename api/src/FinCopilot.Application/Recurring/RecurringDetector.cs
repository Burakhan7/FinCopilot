using FinCopilot.Domain.Enrichment;
using FinCopilot.Domain.Rules;

namespace FinCopilot.Application.Recurring;

/// <summary>Düzenli kalem tespitine giren bir hareket (hesap ya da kart; <see cref="RecurringItemWriter"/> doldurur).</summary>
public sealed record RecurringTx
{
    public required Guid Id { get; init; }
    /// <summary>"account" ya da "card".</summary>
    public required string Source { get; init; }
    public required string Key { get; init; }
    public required string Name { get; init; }
    public Guid? MerchantId { get; init; }
    public required DateTimeOffset At { get; init; }
    /// <summary>TR takvim günü.</summary>
    public required DateOnly Date { get; init; }
    public required decimal Amount { get; init; }
    public required string Direction { get; init; }
    public required string Kind { get; init; }
    public string? IslTur { get; init; }
    public string? IslAmc { get; init; }
    public int? CategoryId { get; init; }
    /// <summary>Kişiye/kişiden transfer (karşı taraf kurum değil, kendi hesabı değil).</summary>
    public bool IsPersonTransfer { get; init; }
}

/// <summary>Tespit edilen düzenli kalem (bir anahtarın serisi).</summary>
public sealed record RecurringSeries
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public Guid? MerchantId { get; init; }
    public required string Type { get; init; }
    public required string Direction { get; init; }
    public required string Source { get; init; }
    public required int PeriodDays { get; init; }
    public int? DayOfMonth { get; init; }
    public required decimal ExpectedAmount { get; init; }
    public required decimal ForecastAmount { get; init; }
    public required decimal Tolerance { get; init; }
    public required bool AmountVariable { get; init; }
    public decimal? PreviousAmount { get; init; }
    public DateTimeOffset? AmountChangedAt { get; init; }
    public required bool PriceIncrease { get; init; }
    public required int Occurrences { get; init; }
    public required DateTimeOffset LastSeenAt { get; init; }
    public required DateOnly NextExpectedDate { get; init; }
    public required string Activity { get; init; }
    public required IReadOnlyList<RecurringTx> Members { get; init; }
}

/// <summary>
/// Tekrarlayan kalem tespiti (İP4-5, K5; kararlar 21.12.2026). Saf fonksiyon: anahtara göre gruplanmış hareketlerden
/// periyot, tutar seviyesi ve durum çıkarır.
/// <list type="bullet">
/// <item>Periyot: ardışık aralıkların medyanı bir banda düşmeli (6–8 → 7, 13–16 → 14, 27–33 → aylık, 85–95 → 90,
/// 355–375 → 365) ve aralıkların ≥ %75'i bantta. Katlı ödemeden sonraki aralık kat sayısına bölünür.</item>
/// <item>En az 3 işlem; islAmc 05/01/11 (maaş, kira, aidat) ile 2. Kişi transferinde en az 3 ve yalnız haftalık/aylık;
/// tutar tespitte kullanılmaz.</item>
/// <item>Tutar: son 6 işlemde ardışık değişimlerin medyanı &gt; %10 → değişken (beklenen = son 3'ün medyanı). Sabitte seviye: yeni seviye
/// ardışık iki işlemle, tek farklı ödeme seviyeyi değiştirmez, ~2/~3 kat → katlı ödeme. Yalnız desenden tanınan
/// tiplerde (abonelik, diğer) tutar tutarlılığı tespit ölçütüdür: değişken olmayacak ve tek seferlik payı ≤ %25.</item>
/// <item>Durum: beklenen + tolerans geçti → overdue; beklenen + periyot + tolerans geçti → inactive.</item>
/// </list>
/// </summary>
public static class RecurringDetector
{
    private static readonly HashSet<string> PurposeCodes = ["05", "01", "11"];
    private static readonly HashSet<string> RentCodes = ["01", "02", "03"];
    private static readonly int Maas = CategoryCatalog.IdOf("maas");
    private static readonly int Kira = CategoryCatalog.IdOf("kira");
    private static readonly int Aidat = CategoryCatalog.IdOf("aidat");
    private static readonly int Abonelik = CategoryCatalog.IdOf("abonelik");
    private static readonly int KrediOdemesi = CategoryCatalog.IdOf("kredi-odemesi");
    private static readonly int KendiHesap = CategoryCatalog.IdOf("kendi-hesaplari-arasi");
    private static readonly HashSet<int> Bills = CategoryCatalog.All
        .Where(c => c.Slug == "fatura" || c.ParentId == CategoryCatalog.IdOf("fatura")).Select(c => c.Id).ToHashSet();

    public static IReadOnlyList<RecurringSeries> Detect(IEnumerable<RecurringTx> txs, DateOnly today, RecurringOptions o) =>
        txs.GroupBy(t => t.Key, StringComparer.Ordinal)
            .Select(g => Series(g.OrderBy(t => t.At).ThenBy(t => t.Id).ToList(), today, o))
            .Where(s => s is not null)
            .Select(s => s!)
            .ToList();

    /// <summary>Beklenen tarihe göre durum. Manuel kalem otomatik inactive olmaz (en fazla overdue).</summary>
    public static string ActivityOf(DateOnly next, int periodDays, DateOnly today, RecurringOptions o, bool manual = false)
    {
        var grace = o.GraceOf(periodDays);
        if (today <= next.AddDays(grace)) return RecurringActivity.Active;
        if (manual || today <= next.AddDays(periodDays + grace)) return RecurringActivity.Overdue;
        return RecurringActivity.Inactive;
    }

    private static RecurringSeries? Series(List<RecurringTx> txs, DateOnly today, RecurringOptions o)
    {
        if (txs.Count < 2) return null;
        var last = txs[^1];
        var hint = TypeHint(txs);
        var byPurpose = txs.Any(t => t.IslAmc is { } a && PurposeCodes.Contains(a));
        var person = hint is null && txs.Count(t => t.IsPersonTransfer) * 2 > txs.Count;
        // Kendi hesabına aktarım (D19) kişi transferi gibi: en az 3 işlem, yalnız haftalık/aylık, tutar tespitte değil.
        var own = hint == RecurringTypes.OwnTransfer;
        var min = person || own ? Math.Max(3, o.MinOccurrences) : byPurpose ? o.MinOccurrencesByPurpose : o.MinOccurrences;
        if (txs.Count < min) return null;

        var amounts = txs.Select(t => t.Amount).ToList();
        var provisionalType = hint ?? (person ? Transfer(last.Direction) : RecurringTypes.Other);
        var tol = o.ToleranceOf(provisionalType);
        var (level, variable, outliers) = Analyze(txs, tol, o);

        // Periyot: katlı ödemeden sonraki aralık kat sayısına bölünür.
        var intervals = new List<double>();
        for (var i = 1; i < txs.Count; i++)
            intervals.Add((txs[i].Date.DayNumber - txs[i - 1].Date.DayNumber) / (double)(level?.Multiples[i - 1] ?? 1));
        var median = Median(intervals);
        var band = o.Bands.FirstOrDefault(b => median >= b.Value[0] && median <= b.Value[1]);
        if (band.Value is null) return null;
        var period = band.Key;
        if (intervals.Count(x => x >= band.Value[0] && x <= band.Value[1]) < o.BandShare * intervals.Count) return null;
        if ((person || own) && !o.PersonTransferPeriods.Contains(period)) return null;

        var type = hint ?? (person ? Transfer(last.Direction)
            : last.Kind == "card" && period == 30 && !variable ? RecurringTypes.Subscription : RecurringTypes.Other);
        if (type != provisionalType)
        {
            tol = o.ToleranceOf(type);
            (level, variable, outliers) = Analyze(txs, tol, o);
        }
        // Yalnız desenden tanınan tiplerde tutar tutarlılığı tespit ölçütü (rastgele alışveriş düzenli kalem olmasın).
        if ((type == RecurringTypes.Other || (type == RecurringTypes.Subscription && hint is null))
            && (variable || level!.OneOffs > (1 - o.BandShare) * txs.Count))
            return null;

        // Değişkende beklenen/tahmin son 3 tutardan; geri dönen tek aykırı değer bu hesaba girmez.
        var last3 = amounts.Where((_, i) => !outliers.Contains(i)).TakeLast(3).ToList();
        var expected = variable ? MedianDecimal(last3) : level!.Expected;
        var forecast = !variable ? expected : last.Direction == "A" ? last3.Min() : last3.Max();
        var priceIncrease = type == RecurringTypes.Subscription && !variable && level!.PriceIncreased(o.PriceIncrease);

        var k = level?.Multiples[^1] ?? 1;
        // Ay günü: aylıkta son 3'ün medyanı, 3 aylık/yıllıkta son işlemin günü (RecurringSchedule: takvim ayı, gün korunur).
        int? day = period == 30 ? (int)Math.Round(Median(txs.TakeLast(3).Select(t => (double)t.Date.Day).ToList()))
            : RecurringSchedule.IsCalendar(period) ? last.Date.Day : null;
        var next = RecurringSchedule.Advance(last.Date, period, k, day);

        return new RecurringSeries
        {
            Key = last.Key,
            Name = own ? RecurringNames.OwnTransfer : last.Name,
            MerchantId = last.MerchantId,
            Type = type,
            Direction = last.Direction,
            Source = type is RecurringTypes.Salary or RecurringTypes.Rent or RecurringTypes.Dues && byPurpose ? "islAmc" : "pattern",
            PeriodDays = period,
            DayOfMonth = day,
            ExpectedAmount = decimal.Round(expected, 2),
            ForecastAmount = decimal.Round(forecast, 2),
            Tolerance = tol,
            AmountVariable = variable,
            PreviousAmount = level?.Previous is { } p ? decimal.Round(p, 2) : null,
            AmountChangedAt = level?.ChangedAt,
            PriceIncrease = priceIncrease,
            Occurrences = txs.Count,
            LastSeenAt = last.At,
            NextExpectedDate = next,
            Activity = ActivityOf(next, period, today, o),
            Members = txs,
        };
    }

    private static string Transfer(string direction) => direction == "A" ? RecurringTypes.TransferIn : RecurringTypes.TransferOut;

    /// <summary>Kesin işaretlerden tip (son işlemden geriye ilk eşleşen); yoksa null (desene ya da kişi transferine kalır).</summary>
    private static string? TypeHint(List<RecurringTx> txs)
    {
        for (var i = txs.Count - 1; i >= 0; i--)
        {
            var t = txs[i];
            if (t.CategoryId == KendiHesap && t.Direction == "B") return RecurringTypes.OwnTransfer;
            if (t.IslTur == "KREDI_ODEMESI" || t.CategoryId == KrediOdemesi) return RecurringTypes.Loan;
            if (t.IslTur is "VERGI_ODEMESI" or "SGK_ODEMESI") return RecurringTypes.Tax;
            if ((t.Direction == "A" && t.IslAmc == "05") || t.CategoryId == Maas) return RecurringTypes.Salary;
            if (t.CategoryId == Kira || (t.IslAmc is { } a && RentCodes.Contains(a))) return RecurringTypes.Rent;
            if (t.CategoryId == Aidat || t.IslAmc == "11") return RecurringTypes.Dues;
            if (t.IslTur == "KURUM_FATURA_ODEMESI" || (t.CategoryId is { } c && Bills.Contains(c))) return RecurringTypes.Bill;
            if (t.CategoryId == Abonelik) return RecurringTypes.Subscription;
        }
        return null;
    }

    /// <summary>
    /// Seviye analizi ve değişken tutar: değişimler dönem başına tutarla (katlı ödeme kat sayısına bölünür, değişim
    /// sayılmaz) hesaplanır; değişkense seviye kullanılmaz (null). Aykırı değerler tüm listedeki sıra numaralarıdır.
    /// </summary>
    private static (LevelResult? Level, bool Variable, HashSet<int> Outliers) Analyze(List<RecurringTx> txs, decimal tol, RecurringOptions o)
    {
        var level = Levels(txs, tol);
        var perPeriod = txs.Select((t, i) => t.Amount / level.Multiples[i]).ToList();
        var (changes, outliers) = BigChanges(perPeriod, o);
        return changes >= o.VariableMinChanges ? (null, true, outliers) : (level, false, outliers);
    }

    /// <summary>
    /// Değişken tutar (karar 22.12.2026): son <c>VariableWindow</c> işlemde ardışık göreli değişimlerden
    /// (|aᵢ − aᵢ₋₁| / aᵢ₋₁) en az <c>VariableMinChanges</c> tanesi eşiği aşıyorsa değişken. Geri dönen sapma: aᵢ önceki
    /// tutardan eşikten fazla farklı ve aᵢ₊₁ önceki tutara eşik içinde dönüyorsa aᵢ tek aykırı değerdir, iki değişim
    /// yerine bir sayılır. Tek basamak (kira artışı) ve tek seferlik ödeme değişken yapmaz; sürekli oynayan tutar yapar.
    /// </summary>
    private static (int Changes, HashSet<int> Outliers) BigChanges(List<decimal> amounts, RecurringOptions o)
    {
        var t = (decimal)o.VariableChange;
        bool Big(decimal from, decimal to) => from > 0 && Math.Abs(to - from) / from > t;
        var start = Math.Max(0, amounts.Count - o.VariableWindow);
        var outliers = new HashSet<int>();
        var changes = 0;
        for (var i = start + 1; i < amounts.Count; i++)
        {
            if (!Big(amounts[i - 1], amounts[i])) continue;
            changes++;
            if (i + 1 < amounts.Count && !Big(amounts[i - 1], amounts[i + 1]))
            {
                outliers.Add(i);
                i++; // aᵢ → aᵢ₊₁ dönüşü aynı sapmanın parçası
            }
        }
        return (changes, outliers);
    }

    private sealed class LevelResult
    {
        public required int[] Multiples { get; init; }
        public required decimal Expected { get; init; }
        public decimal? Previous { get; init; }
        public DateTimeOffset? ChangedAt { get; init; }
        public required int OneOffs { get; init; }
        /// <summary>Son tutar ile önceki seviye (değişimden önceki ya da son işlemden önceki seviye içi tutarlar).</summary>
        public required decimal LastAmount { get; init; }
        public decimal? LevelBeforeLast { get; init; }

        public bool PriceIncreased(decimal threshold) =>
            (Previous is { } p && Expected > p * (1 + threshold))
            || (LevelBeforeLast is { } b && LastAmount > b * (1 + threshold));
    }

    /// <summary>
    /// Tutar seviyesi (sabit tutarlı seri): tolerans içi → seviye; ~2/~3 kat → katlı ödeme; değilse aday yeni seviye,
    /// sonraki işlem ona tolerans içindeyse seviye değişimi (önceki seviye ve tarih tutulur), değilse tek seferlik.
    /// Beklenen = bugünkü seviyenin son 3 işleminin medyanı.
    /// </summary>
    private static LevelResult Levels(List<RecurringTx> txs, decimal tol)
    {
        bool Within(decimal a, decimal reference) => Math.Abs(a - reference) <= tol * reference;
        var multiples = Enumerable.Repeat(1, txs.Count).ToArray();
        var inLevel = new List<decimal> { txs[0].Amount };
        var level = txs[0].Amount;
        decimal? previous = null;
        DateTimeOffset? changedAt = null;
        int? pending = null;
        var oneOffs = 0;
        decimal? beforeLast = null;

        for (var i = 1; i < txs.Count; i++)
        {
            var a = txs[i].Amount;
            if (pending is { } p)
            {
                pending = null;
                if (Within(a, txs[p].Amount))
                {
                    previous = level;
                    changedAt = txs[p].At;
                    inLevel = [txs[p].Amount, a];
                    level = MedianDecimal(inLevel);
                    continue;
                }
                oneOffs++;
            }
            if (Within(a, level))
            {
                if (i == txs.Count - 1) beforeLast = level;
                inLevel.Add(a);
                level = MedianDecimal(inLevel.TakeLast(3).ToList());
            }
            else
            {
                // Katlı ödeme yalnız tolerans < 1/3 iken: aralıklar (1 ± t)·L ile 2(1 ± t)·L çakışmasın (faturada %50 yok).
                var k = tol < 1m / 3 ? Array.Find([2, 3], m => Within(a, m * level)) : 0;
                if (k > 0) multiples[i] = k;
                else pending = i;
            }
        }
        if (pending is not null) oneOffs++;

        return new LevelResult
        {
            Multiples = multiples,
            Expected = level,
            Previous = previous,
            ChangedAt = changedAt,
            OneOffs = oneOffs,
            LastAmount = txs[^1].Amount,
            LevelBeforeLast = beforeLast,
        };
    }

    private static double Median(List<double> xs)
    {
        var s = xs.Order().ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    private static decimal MedianDecimal(List<decimal> xs)
    {
        var s = xs.Order().ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }
}
