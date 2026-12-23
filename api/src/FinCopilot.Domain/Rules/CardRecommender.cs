using System.Globalization;

namespace FinCopilot.Domain.Rules;

/// <summary>Öneriye giren kredi kartı.</summary>
/// <param name="NextStatementDate">Sıradaki kesim (08 <c>sonrakiHesapKesimTarihi</c> ya da son kesim + 1 ay).</param>
/// <param name="NextDueDate">Sıradaki kesimin son ödemesi; kesim–son ödeme farkı sonraki dönemlere de uygulanır.</param>
/// <param name="AvailableLimit">Kalan limit (bankadan ya da yedek hesapla); bilinmiyorsa null (aday olmaz).</param>
/// <param name="LimitSource"><c>bank</c> / <c>calculated</c></param>
/// <param name="Overdue">Önceki dönem asgarisi son ödeme geçtiği hâlde ödenmemiş (gecikmede).</param>
/// <param name="CutoffInclusive">Kesim günü yapılan harcama bu döneme girer mi (bankaya göre ayar).</param>
public sealed record CardOption(
    Guid CardId, string Name, string BankName, DateOnly? NextStatementDate, DateOnly? NextDueDate, decimal? CreditLimit,
    decimal? AvailableLimit, string LimitSource, bool Overdue, bool CutoffInclusive = true);

/// <param name="StatementDate">Harcamanın gireceği ekstrenin kesim tarihi.</param>
/// <param name="InterestFreeDays">Son ödeme − harcama günü.</param>
/// <param name="HighUtilization">Harcamadan sonra limit kullanımı eşiği aşıyor (elenmez, sona konur).</param>
/// <param name="Notes">Kesim günü notu, bekleme ipucu.</param>
public sealed record CardChoice(
    CardOption Card, DateOnly StatementDate, DateOnly DueDate, int InterestFreeDays, decimal LimitAfter, decimal UtilizationAfter,
    bool HighUtilization, string Reason, IReadOnlyList<string> Notes);

public sealed record CardExclusion(CardOption Card, string Reason);

/// <param name="Recommended">Yoksa hiçbir kart uygun değil.</param>
public sealed record CardRecommendation(
    CardChoice? Recommended, IReadOnlyList<CardChoice> Alternatives, IReadOnlyList<CardExclusion> Excluded, string Explanation);

/// <summary>
/// Kart önerisi (İP5-3, kararlar 22.12.2026). Aday: gecikmede olmayan, kalan limiti harcamanın <b>toplam</b> tutarına
/// (taksitlide de) yeten kredi kartı. Harcama tarihi kesimden önceyse (ayarla kesim günü dahil) bu dönemin ekstresine,
/// sonraysa sonrakine girer; faizsiz gün = o ekstrenin son ödemesi − harcama günü. Sıralama: limit kullanımı eşiği
/// aşmayanlar önce, sonra faizsiz gün azalan, kalan limit azalan.
/// </summary>
public static class CardRecommender
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public const decimal DefaultUtilizationThreshold = 0.90m;

    public static CardRecommendation Recommend(IReadOnlyList<CardOption> cards, decimal amount, DateOnly date,
        decimal utilizationThreshold = DefaultUtilizationThreshold)
    {
        var choices = new List<CardChoice>();
        var excluded = new List<CardExclusion>();
        foreach (var c in cards)
        {
            if (c.NextStatementDate is null || c.NextDueDate is null) { excluded.Add(new(c, "Kesim ve son ödeme tarihi bilinmiyor.")); continue; }
            if (c.Overdue) { excluded.Add(new(c, "Önceki dönemin asgari ödemesi yapılmamış (gecikmede).")); continue; }
            if (c.AvailableLimit is not { } available) { excluded.Add(new(c, "Kalan limit bilinmiyor.")); continue; }
            if (available < amount)
            {
                excluded.Add(new(c, string.Format(Tr, "Kalan limit ({0:N2} TL) harcamaya ({1:N2} TL) yetmiyor.", available, amount)));
                continue;
            }
            choices.Add(Choose(c, amount, date, available, utilizationThreshold));
        }

        var ordered = choices.OrderBy(x => x.HighUtilization).ThenByDescending(x => x.InterestFreeDays)
            .ThenByDescending(x => x.LimitAfter).ToList();
        var best = ordered.FirstOrDefault();
        var explanation = best is null
            ? "Uygun kredi kartı yok: kartlar gecikmede ya da kalan limit yetmiyor."
            : string.Format(Tr, "{0} ({1}) öneriliyor: harcama {2:dd.MM.yyyy} kesimli ekstreye girer, son ödeme {3:dd.MM.yyyy}, {4} gün faizsiz.",
                best.Card.Name, best.Card.BankName, best.StatementDate, best.DueDate, best.InterestFreeDays);
        return new CardRecommendation(best, ordered.Skip(1).ToList(), excluded, explanation);
    }

    /// <summary>Harcamanın gireceği kesim: sıradaki kesimden başlayarak, tarih kesimden önceyse (kesim günü ayara göre) o kesim.</summary>
    public static (DateOnly Statement, DateOnly Due) CycleFor(CardOption c, DateOnly date)
    {
        var next = c.NextStatementDate ?? throw new ArgumentException("Kesim tarihi yok.", nameof(c));
        var gap = (c.NextDueDate ?? throw new ArgumentException("Son ödeme tarihi yok.", nameof(c))).DayNumber - next.DayNumber;
        var day = next.Day;
        var statement = next;
        // Harcama sıradaki kesimden önceyse yine sıradaki kesime girer (önceki kesim kapanmış: geçmiş tarih öneride yok).
        for (var k = 1; !Belongs(date, statement, c.CutoffInclusive) && k < 240; k++)
            statement = AddMonths(next, k, day);
        return (statement, statement.AddDays(gap));
    }

    private static bool Belongs(DateOnly date, DateOnly statement, bool inclusive) => inclusive ? date <= statement : date < statement;

    /// <summary>Ay ekler, günü ay sonuna kırpar (31 → 30/28).</summary>
    public static DateOnly AddMonths(DateOnly from, int months, int day)
    {
        var m = new DateOnly(from.Year, from.Month, 1).AddMonths(months);
        return m.AddDays(Math.Min(day, DateTime.DaysInMonth(m.Year, m.Month)) - 1);
    }

    private static CardChoice Choose(CardOption c, decimal amount, DateOnly date, decimal available, decimal threshold)
    {
        var (statement, due) = CycleFor(c, date);
        var days = due.DayNumber - date.DayNumber;
        var after = available - amount;
        var utilization = c.CreditLimit is > 0 and { } limit ? Math.Round((limit - after) / limit, 4) : 0m;
        var high = utilization > threshold;
        var notes = new List<string>();
        if (date == statement && c.CutoffInclusive)
            notes.Add("Kesim günü: banka işlemi ertesi gün kaydederse sonraki ekstreye girebilir; bu durumda süre daha uzun olur.");
        // Bekleme ipucu: kesim günü ya da bir gün öncesinde, kesimden sonraki ilk güne beklemek sonraki ekstreye taşır.
        var waitUntil = c.CutoffInclusive ? statement.AddDays(1) : statement;
        var wait = waitUntil.DayNumber - date.DayNumber;
        if (wait is >= 1 and <= 2)
        {
            var (_, laterDue) = CycleFor(c, waitUntil);
            var gain = laterDue.DayNumber - waitUntil.DayNumber - days;
            if (gain > 0)
                notes.Add(string.Format(Tr, "{0} gün beklersen ({1:dd.MM.yyyy}) {2} gün daha faizsiz.", wait, waitUntil, gain));
        }
        if (high)
            notes.Add(string.Format(Tr, "Harcamadan sonra limit kullanımı %{0:0} olur (eşik %{1:0}).", utilization * 100, threshold * 100));
        var reason = string.Format(Tr, "{0} gün faizsiz, harcamadan sonra kalan limit {1:N2} TL ({2}).",
            days, after, c.LimitSource == "bank" ? "bankadan" : "hesaplandı");
        return new CardChoice(c, statement, due, days, after, utilization, high, reason, notes);
    }
}
