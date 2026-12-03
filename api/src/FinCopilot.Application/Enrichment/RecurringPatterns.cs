using System.Globalization;
using System.Text;

namespace FinCopilot.Application.Enrichment;

public sealed record Occurrence(DateOnly Date, decimal Amount);

/// <param name="PreviousAmount">Son tutar öncekinden toleransın üstünde farklıysa önceki tutar (fiyat artışı).</param>
public sealed record DetectedPattern(
    int PeriodDays,
    decimal ExpectedAmount,
    decimal Tolerance,
    DateOnly LastDate,
    DateOnly NextDate,
    int? DayOfMonth,
    decimal? PreviousAmount);

/// <summary>
/// <c>detect_recurring_items</c> kural katmanı (deterministik, birim testli): aynı karşı
/// tarafa en az 3 kez, düzenli aralıkla (haftalık / aylık), benzer tutarla ve hâlâ süren ödeme.
/// Eşikler burada sabit; ML/LLM katmanı (⚖ #3) ileride üstüne gelir.
/// </summary>
public static class RecurringPatterns
{
    public const int MinOccurrences = 3;

    /// <summary>Tutar, medyandan en fazla bu oranda sapabilir (fiyat artışlarına izin vermek için geniş).</summary>
    public const decimal AmountSpread = 0.35m;

    private static readonly (int Period, int Min, int Max, int Slack)[] Periods =
    [
        (7, 6, 8, 1),
        (30, 26, 35, 5),
    ];

    public static DetectedPattern? Detect(IReadOnlyList<Occurrence> items, DateOnly today)
    {
        // Aynı gün birden çok çekim tek olay sayılır (toplamı).
        var occ = items.GroupBy(o => o.Date)
            .Select(g => new Occurrence(g.Key, g.Sum(o => o.Amount)))
            .OrderBy(o => o.Date)
            .ToList();
        if (occ.Count < MinOccurrences)
            return null;

        var gaps = occ.Zip(occ.Skip(1), (a, b) => b.Date.DayNumber - a.Date.DayNumber).ToList();
        var medianGap = Median(gaps.Select(g => (decimal)g).ToList());
        var match = Periods.Where(p => medianGap >= p.Min && medianGap <= p.Max).Select(p => (int?)p.Period).FirstOrDefault();
        if (match is not { } period)
            return null;
        var slack = Periods.First(p => p.Period == period).Slack;
        var regular = gaps.Count(g => Math.Abs(g - (int)medianGap) <= slack);
        if (regular < Math.Ceiling(gaps.Count * 0.8))
            return null;

        var amounts = occ.Select(o => o.Amount).ToList();
        var medianAmount = Median(amounts);
        if (medianAmount <= 0 || amounts.Any(a => Math.Abs(a - medianAmount) > medianAmount * AmountSpread))
            return null;

        var last = occ[^1];
        // Bir buçuk periyottan uzun süredir yoksa bitmiş sayılır.
        if (today.DayNumber - last.Date.DayNumber > period * 3 / 2)
            return null;

        var expected = last.Amount;
        var recent = amounts.TakeLast(3).ToList();
        var tolerance = Math.Round(recent.Max(a => Math.Abs(a - recent.Average())), 2);
        var previous = occ.Count >= 2 ? occ[^2].Amount : (decimal?)null;
        var increased = previous is { } p && expected - p > Math.Max(0.01m, p * 0.05m) ? previous : null;

        var next = period == 30 ? last.Date.AddMonths(1) : last.Date.AddDays(period);
        return new DetectedPattern(period, expected, tolerance, last.Date, next,
            period == 30 ? last.Date.Day : null, increased);
    }

    /// <summary>
    /// Karşı taraf anahtarı: büyük harf, rakam ve işaretler atılır, ilk 3 kelime.
    /// "NETFLIX.COM 4521 AMSTERDAM" → "NETFLIX COM AMSTERDAM", "OPENAI *CHATGPT" → "OPENAI CHATGPT".
    /// </summary>
    public static string? NormalizeCounterparty(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var upper = raw.ToUpper(CultureInfo.GetCultureInfo("tr-TR"));
        var sb = new StringBuilder(upper.Length);
        foreach (var ch in upper)
            sb.Append(char.IsLetter(ch) ? ch : ' ');
        var words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3).ToArray();
        return words.Length == 0 ? null : string.Join(' ', words);
    }

    private static decimal Median(List<decimal> values)
    {
        var s = values.Order().ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }
}
