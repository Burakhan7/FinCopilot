using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Enrichment;

public static class RecurringTypes
{
    public const string Subscription = "subscription";
    public const string Rent = "rent";
    public const string Dues = "dues";
    public const string Salary = "salary";
    public const string Bill = "bill";
    public const string Loan = "loan";
    public const string Other = "other";
}

public static class RecurringStatus
{
    public const string Suggested = "suggested";
    public const string Confirmed = "confirmed";
    public const string Rejected = "rejected";
    public const string Manual = "manual";
}

/// <summary>
/// ÖHVPS işlem türleri (islTur) içinde kendi paramızın yer değiştirmesi olanlar: harcama /
/// tekrarlayan ödeme sayılmaz. Kart borcu ödemesi (KK_ODEMESI) kart tarafında zaten sayılır.
/// Kendi hesaplar arası HAVALE/EFT/FAST ayırt edilemiyor (⚖).
/// </summary>
public static class InternalMovements
{
    public static readonly string[] IslTur =
    [
        "KK_ODEMESI", "YATIRIM_HESABINA_AKTARIM", "YATIRIM_HESABINDAN_AKTARIM", "DOVIZ_ALIM", "DOVIZ_SATIM",
    ];
}

/// <summary>
/// <c>detect_recurring_items</c>: kullanıcının son 13 ayında düzenli tekrar eden ödemeleri bulur,
/// <c>recurring_items</c>'a yazar (yeni olanlar "suggested") ve işlemleri bağlar.
/// Kullanıcının reddettiği kalem tekrar önerilmez; onayladığı kalemin durumu korunur.
/// </summary>
public sealed class RecurringDetector(IAppDbContext db, TimeProvider clock)
{
    private sealed record Tx(Guid Id, bool IsCard, DateTimeOffset At, decimal Amount, string Direction,
        string? Text, string? IslAmc, string? IslTur, Guid? MerchantId, string? MerchantName);

    public async Task<int> DetectAsync(Guid userId, CancellationToken ct)
    {
        var today = LocalCalendar.Today(clock);
        var since = clock.GetUtcNow().AddDays(-400);

        var accountTx = await (
            from t in db.Transactions
            join a in db.Accounts on t.AccountId equals a.Id
            join m in db.Merchants on t.MerchantId equals m.Id into mg
            from m in mg.DefaultIfEmpty()
            where a.UserId == userId && a.IsActive && t.OccurredAt >= since
                  && t.Direction != "N" && (t.IslTur == null || !InternalMovements.IslTur.Contains(t.IslTur))
            select new Tx(t.Id, false, t.OccurredAt, t.Amount, t.Direction,
                t.CounterpartyName ?? t.DescriptionRaw, t.IslAmc, t.IslTur, t.MerchantId, m == null ? null : m.DisplayName))
            .ToListAsync(ct);
        var cardTx = await (
            from t in db.CardTransactions
            join k in db.Cards on t.CardId equals k.Id
            join m in db.Merchants on t.MerchantId equals m.Id into mg
            from m in mg.DefaultIfEmpty()
            where k.UserId == userId && k.IsActive && k.KartTipi != CardTypes.Debit
                  && t.OccurredAt >= since && t.Direction == "B" && t.InstallmentCount <= 1
            select new Tx(t.Id, true, t.OccurredAt, t.Amount, t.Direction,
                t.MerchantRaw ?? t.DescriptionRaw, null, t.IslTuru, t.MerchantId, m == null ? null : m.DisplayName))
            .ToListAsync(ct);

        var existing = await db.RecurringItems.Where(r => r.UserId == userId)
            .ToDictionaryAsync(r => r.CounterpartyKey ?? r.Id.ToString(), ct);
        var links = new Dictionary<Guid, (Guid TxId, bool IsCard)[]>();
        var found = 0;

        foreach (var group in accountTx.Concat(cardTx).GroupBy(KeyOf).Where(g => g.Key is not null))
        {
            var items = group.ToList();
            var pattern = RecurringPatterns.Detect(
                items.Select(t => new Occurrence(LocalCalendar.DateOf(t.At), Math.Abs(t.Amount))).ToList(), today);
            if (pattern is null)
                continue;

            if (!existing.TryGetValue(group.Key!, out var item))
            {
                item = new RecurringItem
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    CounterpartyKey = group.Key,
                    Type = RecurringTypes.Other,
                    Name = "",
                    Status = RecurringStatus.Suggested,
                    Source = "pattern",
                };
                db.RecurringItems.Add(item);
                existing[group.Key!] = item;
            }
            if (item.Status == RecurringStatus.Rejected)
                continue;

            var (type, source) = Classify(items);
            item.Type = type;
            item.Source = item.Status == RecurringStatus.Manual ? item.Source : source;
            item.Name = Truncate(items.Last().MerchantName ?? Title(items.OrderBy(t => t.At).Last().Text) ?? group.Key!, 128);
            item.MerchantId = items.Select(t => t.MerchantId).LastOrDefault(m => m is not null);
            item.ExpectedAmount = pattern.ExpectedAmount;
            item.AmountTolerance = pattern.Tolerance;
            item.PeriodDays = pattern.PeriodDays;
            item.DayOfMonth = pattern.DayOfMonth;
            item.LastSeenAt = items.Max(t => t.At);
            item.NextExpectedDate = pattern.NextDate;
            links[item.Id] = items.Select(t => (t.Id, t.IsCard)).ToArray();
            found++;
        }
        await db.SaveChangesAsync(ct);

        foreach (var (itemId, txs) in links)
        {
            var accountIds = txs.Where(t => !t.IsCard).Select(t => t.TxId).ToList();
            var cardIds = txs.Where(t => t.IsCard).Select(t => t.TxId).ToList();
            foreach (var t in await db.Transactions.Where(t => accountIds.Contains(t.Id)).ToListAsync(ct))
                t.RecurringItemId = itemId;
            foreach (var t in await db.CardTransactions.Where(t => cardIds.Contains(t.Id)).ToListAsync(ct))
                t.RecurringItemId = itemId;
        }
        await db.SaveChangesAsync(ct);
        return found;
    }

    /// <summary>
    /// Kaynak + yön + karşı taraf. İşyeri tanınmışsa onun id'si, değilse normalize açıklama.
    /// Kaynak önekli ("card:" / "acct:") olduğundan kart aboneliği hesap ödemesinden ayrılır.
    /// </summary>
    private static string? KeyOf(Tx t)
    {
        var who = t.MerchantId is { } m ? $"m:{m:N}" : RecurringPatterns.NormalizeCounterparty(t.Text);
        if (who is null)
            return null;
        return $"{(t.IsCard ? RecurringKeys.CardPrefix : RecurringKeys.AccountPrefix)}{(t.Direction == "A" ? "in" : "out")}:{who}";
    }

    private static (string Type, string Source) Classify(List<Tx> items)
    {
        var amc = items.Select(t => t.IslAmc).Where(a => a is not null).GroupBy(a => a).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key;
        var byAmc = amc switch
        {
            "01" or "02" or "03" => RecurringTypes.Rent,
            "05" => RecurringTypes.Salary,
            "11" => RecurringTypes.Dues,
            "14" => RecurringTypes.Loan,
            _ => null,
        };
        if (byAmc is not null)
            return (byAmc, "islAmc");

        var first = items[0];
        if (first.IsCard)
            return (RecurringTypes.Subscription, "pattern");
        if (first.Direction == "A")
            return (RecurringTypes.Other, "pattern");
        return items.Any(t => t.IslTur == "KURUM_FATURA_ODEMESI") ? (RecurringTypes.Bill, "pattern")
            : items.Any(t => t.IslTur == "KREDI_ODEMESI") ? (RecurringTypes.Loan, "pattern")
            : (RecurringTypes.Other, "pattern");
    }

    private static string? Title(string? raw)
    {
        var n = RecurringPatterns.NormalizeCounterparty(raw);
        return n is null ? null : System.Globalization.CultureInfo.GetCultureInfo("tr-TR").TextInfo.ToTitleCase(n.ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")));
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

public static class RecurringKeys
{
    public const string CardPrefix = "card:";
    public const string AccountPrefix = "acct:";

    public static bool IsCard(string? key) => key?.StartsWith(CardPrefix, StringComparison.Ordinal) == true;
    public static bool IsIncome(string? key) => key?.Contains(":in:", StringComparison.Ordinal) == true;
}
