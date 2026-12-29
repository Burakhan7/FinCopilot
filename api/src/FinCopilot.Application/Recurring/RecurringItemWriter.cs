using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Recurring;

public sealed record RecurringResult(int Detected, int Created, int Linked);

/// <summary>
/// Düzenli kalemleri yazar (İP4-5): adayları yükler, <see cref="RecurringDetector"/> ile seriyi bulur, kalemleri
/// anahtara göre günceller, hareketlere <c>recurring_item_id</c> bağlar. İdempotent: her çalışmada baştan hesaplanır.
/// <list type="bullet">
/// <item>Adaylar: hesap hareketleri ve kredi kartı alışverişleri (<see cref="SpendingScope"/>; banka kartı 09 satırı yok,
/// eşleşen banka kartı harcaması hesaptaki tek kayıt). Kategorisizler dahil (D12). KK ödemesi, kendi hesapları arası,
/// iadeler, provizyon ve taksit satırları girmez.</item>
/// <item>Anahtar: işyeri → maskeli IBAN → normalize karşı taraf adı → normalize açıklama; yön dahil.</item>
/// <item>Kullanıcının kararı (<c>status</c>) tespitle değişmez: reddedilen kalem güncellenmez ve bağlanmaz; manuel
/// kalem otomatik inactive olmaz. Gözlem alanları (tutar, tarihler, <c>activity</c>) her çalışmada güncellenir; artık
/// tespit edilmeyen kalemin durumu saklı beklenen tarihten hesaplanır.</item>
/// </list>
/// </summary>
public sealed class RecurringItemWriter(IAppDbContext db, IOptions<RecurringOptions> options, TimeProvider clock)
{
    private static readonly int OwnTransfer = CategoryCatalog.IdOf("kendi-hesaplari-arasi");
    private static readonly int CcPayment = CategoryCatalog.IdOf("kredi-karti-odemesi");
    private static readonly int Refund = CategoryCatalog.IdOf("iade");
    private const string DebitPurchase = "UYE_ISYERI_ISLEMLERI";
    private const int KeyLength = 128;

    public async Task<RecurringResult> RunAsync(Guid userId, CancellationToken ct)
    {
        var o = options.Value;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TurkeyTime.Offset).DateTime);

        var accountRows = await SpendingScope.AccountRows(db, userId)
            .Where(t => (t.Direction == "A" || t.Direction == "B")
                // D19: giden kendi hesapları arası aktarım da seri olur (own_transfer); gelen bacak girmez.
                && (t.CategoryId == null || ((t.CategoryId != OwnTransfer || t.Direction == "B") && t.CategoryId != CcPayment && t.CategoryId != Refund))
                && (t.IslTur == null || t.IslTur != CardPaymentRules.CcPaymentIslTur)
                && (t.MatchSource == null || t.MatchSource != TransactionMatchSource.CardPayment)
                && t.RefundOfTransactionId == null
                && !(t.Direction == "A" && t.IslTur == DebitPurchase))
            .ToListAsync(ct);
        var cardRows = await SpendingScope.RecurringCandidateCardRows(db, userId)
            .Where(m => m.CategoryId == null || (m.CategoryId != CcPayment && m.CategoryId != Refund))
            .ToListAsync(ct);

        var merchantIds = accountRows.Select(t => t.MerchantId).Concat(cardRows.Select(m => m.MerchantId))
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
        var merchantNames = await db.Merchants.Where(m => merchantIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.DisplayName, ct);

        var inputs = accountRows.Select(t => FromAccount(t, merchantNames))
            .Concat(cardRows.Select(m => FromCard(m, merchantNames)))
            .Where(x => x is not null).Select(x => x!).ToList();
        var series = RecurringDetector.Detect(inputs, today, o);

        var items = await db.RecurringItems.Where(r => r.UserId == userId).ToListAsync(ct);
        var byKey = items.Where(r => r.CounterpartyKey is not null)
            .GroupBy(r => r.CounterpartyKey!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var links = new Dictionary<Guid, Guid>(); // hareket → kalem
        var touched = new HashSet<Guid>();
        var created = 0;

        foreach (var s in series)
        {
            // Aynı anahtar + periyot önce (reddedildiyse bir daha önerilmez, seviye değişse de); yoksa reddedilmemiş kalem
            // periyodunu günceller; yalnız farklı periyotla reddedilmiş kalem varsa yeni öneri.
            var sameKey = byKey.TryGetValue(s.Key, out var list) ? list : byKey[s.Key] = [];
            var item = sameKey.FirstOrDefault(r => r.PeriodDays == s.PeriodDays)
                       ?? sameKey.FirstOrDefault(r => r.Status != RecurringStatus.Rejected)
                       ?? AdoptManual(items, s, o);
            if (item is not null && item.CounterpartyKey is null)
            {
                // Elle eklenen kalem bu seriyle eşleşti: yeni öneri yok, hareketler ona bağlanır, artık gözlenir.
                item.CounterpartyKey = s.Key;
                sameKey.Add(item);
            }
            if (item is null)
            {
                item = new RecurringItem
                {
                    Id = Guid.NewGuid(), UserId = userId, Type = s.Type, Name = s.Name, CounterpartyKey = s.Key,
                    Status = RecurringStatus.Suggested, Source = s.Source, PeriodDays = s.PeriodDays,
                };
                db.RecurringItems.Add(item);
                sameKey.Add(item);
                created++;
            }
            if (item.Status == RecurringStatus.Rejected) continue;
            touched.Add(item.Id);
            Apply(item, s, today, o);
            foreach (var m in s.Members) links[m.Id] = item.Id;
        }

        // Artık tespit edilmeyen kalem: durumu saklı beklenen tarihten (seri eşiğin altına düştü ya da hareket gelmedi).
        foreach (var item in items.Where(r => !touched.Contains(r.Id) && r.Status != RecurringStatus.Rejected
                     && r.NextExpectedDate is not null && r.PeriodDays > 0))
        {
            // Elle eklenen ve hareketle eşleşmeyen kalem: ödeme gözlenemez, tarih geçince sonraki döneme kayar (tahminde kalır).
            if (item.Status == RecurringStatus.Manual && item.CounterpartyKey is null)
                item.NextExpectedDate = RollForward(item.NextExpectedDate!.Value, item.PeriodDays, item.DayOfMonth, today);
            item.Activity = RecurringDetector.ActivityOf(item.NextExpectedDate!.Value, item.PeriodDays, today, o,
                item.Status == RecurringStatus.Manual);
        }

        var linked = 0;
        var linkedAccounts = await SpendingScope.AccountRows(db, userId).Where(t => t.RecurringItemId != null).ToListAsync(ct);
        foreach (var t in accountRows.Concat(linkedAccounts).DistinctBy(t => t.Id))
            linked += Link(links, t.Id, t.RecurringItemId, v => t.RecurringItemId = v);
        var linkedCards = await (from m in db.CardTransactions
                                 join c in db.Cards on m.CardId equals c.Id
                                 where c.UserId == userId && m.RecurringItemId != null
                                 select m).ToListAsync(ct);
        foreach (var m in cardRows.Concat(linkedCards).DistinctBy(m => m.Id))
            linked += Link(links, m.Id, m.RecurringItemId, v => m.RecurringItemId = v);

        await db.SaveChangesAsync(ct);
        return new RecurringResult(series.Count, created, linked);
    }

    /// <summary>
    /// Tespit edilen seriye uyan, henüz hareketle eşleşmemiş elle kalem (İP4-6 ek, 22.12.2026): aynı tip, yön ve periyot,
    /// tutar <see cref="RecurringOptions.ManualMatchAmount"/> içinde, gün ±<see cref="RecurringOptions.ManualMatchDays"/>
    /// (periyot içinde döngüsel). Birden çok aday varsa tutarı en yakın olan.
    /// </summary>
    private static RecurringItem? AdoptManual(List<RecurringItem> items, RecurringSeries s, RecurringOptions o) =>
        items.Where(r => r.Status == RecurringStatus.Manual && r.CounterpartyKey is null && r.Type == s.Type
                         && r.Direction == s.Direction && r.PeriodDays == s.PeriodDays && r.ExpectedAmount > 0
                         && Math.Abs(s.ExpectedAmount - r.ExpectedAmount) <= o.ManualMatchAmount * r.ExpectedAmount
                         && r.NextExpectedDate is { } next && DayGap(next, s.NextExpectedDate, s.PeriodDays) <= o.ManualMatchDays)
            .OrderBy(r => Math.Abs(s.ExpectedAmount - r.ExpectedAmount)).FirstOrDefault();

    /// <summary>İki tarihin periyoda göre döngüsel gün farkı (aylıkta ayın günü; ör. 30 ile 2 → 2 gün).</summary>
    private static int DayGap(DateOnly a, DateOnly b, int period)
    {
        if (period == 30)
        {
            var d = Math.Abs(a.Day - b.Day);
            return Math.Min(d, 31 - d);
        }
        var gap = Math.Abs(a.DayNumber - b.DayNumber) % period;
        return Math.Min(gap, period - gap);
    }

    /// <summary>Bugünden önceki beklenen tarihi periyotla ileri taşır (aylıkta ayın günü korunur, ay sonu kırpılır).</summary>
    public static DateOnly RollForward(DateOnly next, int period, int? dayOfMonth, DateOnly today)
    {
        while (next < today)
        {
            if (period == 30 && dayOfMonth is { } d)
            {
                var m = new DateOnly(next.Year, next.Month, 1).AddMonths(1);
                next = m.AddDays(Math.Min(d, DateTime.DaysInMonth(m.Year, m.Month)) - 1);
            }
            else next = next.AddDays(period);
        }
        return next;
    }

    private static int Link(Dictionary<Guid, Guid> links, Guid id, Guid? current, Action<Guid?> set)
    {
        Guid? target = links.TryGetValue(id, out var item) ? item : null;
        if (current == target) return target is null ? 0 : 1;
        set(target);
        return target is null ? 0 : 1;
    }

    private static void Apply(RecurringItem item, RecurringSeries s, DateOnly today, RecurringOptions o)
    {
        item.LastSeenAt = s.LastSeenAt;
        item.Occurrences = s.Occurrences;
        item.NextExpectedDate = s.NextExpectedDate;
        if (item.Status == RecurringStatus.Manual)
        {
            // Kullanıcının girdiği tutar ve periyot korunur; manuel kalem otomatik inactive olmaz.
            item.Activity = RecurringDetector.ActivityOf(s.NextExpectedDate, item.PeriodDays > 0 ? item.PeriodDays : s.PeriodDays,
                today, o, manual: true);
            return;
        }
        // Kullanıcının düzelttiği alanlar korunur (İP4-6).
        if (!item.TypeUserSet) item.Type = s.Type;
        if (!item.NameUserSet) item.Name = s.Name;
        item.MerchantId = s.MerchantId;
        item.Direction = s.Direction;
        item.Source = s.Source;
        item.PeriodDays = s.PeriodDays;
        item.DayOfMonth = s.DayOfMonth;
        item.Activity = s.Activity;
        if (item.AmountUserSet) return; // kullanıcının tutarı: seviye değişimi, değişkenlik ve fiyat artışı çalışmaz
        item.ExpectedAmount = s.ExpectedAmount;
        item.ForecastAmount = s.ForecastAmount;
        item.AmountTolerance = s.Tolerance;
        item.AmountVariable = s.AmountVariable;
        item.PreviousAmount = s.PreviousAmount;
        item.AmountChangedAt = s.AmountChangedAt;
        item.PriceIncrease = s.PriceIncrease;
    }

    private static RecurringTx? FromAccount(Transaction t, Dictionary<Guid, string> merchants)
    {
        var counterparty = DescriptionNormalizer.Normalize(t.CounterpartyName);
        var description = DescriptionNormalizer.Normalize(t.MerchantNameClean ?? t.DescriptionRaw);
        var transfer = t.IslTur is not null && CategoryRules.TransferTypes.Contains(t.IslTur);
        var person = transfer && counterparty.Length > 0
            && OrganizationRules.KindOf(counterparty, description) == OrganizationKind.None;
        var key = t.MerchantId is { } mid ? $"m:{mid}"
            : !string.IsNullOrWhiteSpace(t.CounterpartyIbanMasked) ? $"iban:{t.CounterpartyIbanMasked.Trim()}:{t.Direction}"
            : counterparty.Length > 0 ? $"cp:{counterparty}:{t.Direction}"
            : description.Length > 0 ? $"d:{description}:{t.Direction}" : null;
        if (key is null) return null;
        var name = t.MerchantId is { } m && merchants.TryGetValue(m, out var n) ? n
            : t.CounterpartyName ?? t.MerchantNameClean ?? t.DescriptionRaw ?? description;
        return new RecurringTx
        {
            Id = t.Id, Source = "account", Key = Truncate(key), Name = Truncate(name.Trim()), MerchantId = t.MerchantId,
            At = t.OccurredAt, Date = DateOnly.FromDateTime(t.OccurredAt.ToOffset(TurkeyTime.Offset).DateTime),
            Amount = t.Amount, Direction = t.Direction, Kind = "account", IslTur = t.IslTur, IslAmc = t.IslAmc,
            CategoryId = t.CategoryId, IsPersonTransfer = person,
        };
    }

    private static RecurringTx? FromCard(CardTransaction m, Dictionary<Guid, string> merchants)
    {
        var description = DescriptionNormalizer.Normalize(m.DescriptionRaw);
        var key = m.MerchantId is { } mid ? $"m:{mid}" : description.Length > 0 ? $"d:{description}:{m.Direction}" : null;
        if (key is null) return null;
        var name = m.MerchantId is { } id && merchants.TryGetValue(id, out var n) ? n : m.DescriptionRaw ?? description;
        return new RecurringTx
        {
            Id = m.Id, Source = "card", Key = Truncate(key), Name = Truncate(name.Trim()), MerchantId = m.MerchantId,
            At = m.OccurredAt, Date = DateOnly.FromDateTime(m.OccurredAt.ToOffset(TurkeyTime.Offset).DateTime),
            Amount = m.Amount, Direction = m.Direction, Kind = "card", CategoryId = m.CategoryId,
        };
    }

    private static string Truncate(string s) => s.Length <= KeyLength ? s : s[..KeyLength];
}
