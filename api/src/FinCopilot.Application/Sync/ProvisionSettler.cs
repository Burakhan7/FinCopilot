using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Enrichment;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Sync;

/// <summary>
/// Bekleyen provizyonları (99) kesin satırlara bağlar ve kesinleşmeyenleri iptal eder (D1). Aynı <c>islemNo</c> ile
/// kesinleşme <see cref="BankDataWriter.UpsertCardTransactionsAsync"/>'ta yerinde olur; burada numarası değişenler:
/// <list type="number">
/// <item>Aday: aynı kart, aynı yön, posted, başka provizyonun hedefi değil, tarih ±<see cref="ProvisionOptions.MatchWindowDays"/>,
/// normalize işyeri adı aynı ve tutar aynı. Dövizlide orijinal tutar ve para birimi aynıysa TL'de
/// <see cref="ProvisionOptions.FxTolerance"/> fark kabul edilir. Ön provizyon MCC'lerinde (<c>mcc_categories.is_preauth</c>:
/// akaryakıt, otel, araç kiralama) kesin tutar ≤ provizyon tutarı yeter; pencere akaryakıtta
/// <see cref="ProvisionOptions.PreauthFuelWindowDays"/>, diğerlerinde <see cref="ProvisionOptions.PreauthLodgingWindowDays"/>.</item>
/// <item>Tek aday (iki yönlü: kesin satır da yalnız bu provizyonun adayı) → provizyon settled, kesin satırı gösterir;
/// kategori kesin satıra taşınır (kullanıcının verdiği kategori kesin satırda varsa korunur). Aksi → pending kalır.</item>
/// <item>99 bu senkronda çekildiyse: orada artık görünmeyen ve son görülmesinin üzerinden
/// <see cref="ProvisionOptions.CancelAfterDays"/> gün geçmiş bekleyen → cancelled (silinmez, toplamlara girmez).</item>
/// </list>
/// </summary>
public sealed class ProvisionSettler(IAppDbContext db, IOptions<ProvisionOptions> options, TimeProvider clock)
{
    private readonly ProvisionOptions _o = options.Value;

    public sealed record Result(int Settled, int Cancelled, int Ambiguous);

    public async Task<Result> RunAsync(Card card, bool provisionFetched, CancellationToken ct)
    {
        var pending = await db.CardTransactions
            .Where(m => m.CardId == card.Id && m.Status == CardTransactionStatus.Pending)
            .ToListAsync(ct);
        if (pending.Count == 0)
            return new(0, 0, 0);

        var mccs = pending.Select(p => p.Mcc).OfType<string>().Distinct().ToList();
        var preauth = (await db.MccCategories.Where(m => m.IsPreauth && mccs.Contains(m.Mcc)).Select(m => m.Mcc).ToListAsync(ct)).ToHashSet();
        TimeSpan WindowOf(CardTransaction p) => TimeSpan.FromDays(p.Mcc is { } m && preauth.Contains(m)
            ? (MccCatalog.IsFuel(m) ? _o.PreauthFuelWindowDays : _o.PreauthLodgingWindowDays)
            : _o.MatchWindowDays);

        var from = pending.Min(p => p.OccurredAt - WindowOf(p));
        var to = pending.Max(p => p.OccurredAt + WindowOf(p));
        var taken = (await db.CardTransactions
            .Where(m => m.CardId == card.Id && m.SettledByCardTransactionId != null)
            .Select(m => m.SettledByCardTransactionId!.Value)
            .ToListAsync(ct)).ToHashSet();
        var posted = await db.CardTransactions
            .Where(m => m.CardId == card.Id && m.Status == CardTransactionStatus.Posted && m.OccurredAt >= from && m.OccurredAt <= to)
            .ToListAsync(ct);

        // Adaylar iki yönlü tekil olmalı: bir provizyonun tek adayı var ve o kesin satır başka bir provizyonun adayı değil
        // (aynı istasyonda iki provizyon + bir kesin satır → hiçbiri eşleşmez).
        var candidates = pending.ToDictionary(p => p.Id, p =>
        {
            var key = DescriptionNormalizer.Normalize(p.DescriptionRaw);
            var isPreauth = p.Mcc is { } m && preauth.Contains(m);
            var window = WindowOf(p);
            return posted.Where(c => !taken.Contains(c.Id) && c.Direction == p.Direction
                    && (c.OccurredAt - p.OccurredAt).Duration() <= window
                    && DescriptionNormalizer.Normalize(c.DescriptionRaw) == key
                    && (isPreauth ? c.Amount > 0 && c.Amount <= p.Amount : SameAmount(p, c)))
                .ToList();
        });
        var claims = candidates.Values.SelectMany(cs => cs).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.Count());

        int settled = 0, cancelled = 0, ambiguous = 0;
        var now = clock.GetUtcNow();
        foreach (var p in pending.OrderBy(p => p.OccurredAt))
        {
            var cs = candidates[p.Id];
            if (cs.Count == 1 && claims[cs[0].Id] == 1)
            {
                var c = cs[0];
                (p.Status, p.SettledByCardTransactionId) = (CardTransactionStatus.Settled, c.Id);
                MoveCategory(p, c);
                settled++;
            }
            else if (cs.Count > 0)
            {
                ambiguous++;
            }
            else if (provisionFetched && p.LastSeenInProvisionAt is { } seen && now - seen >= TimeSpan.FromDays(_o.CancelAfterDays))
            {
                p.Status = CardTransactionStatus.Cancelled;
                cancelled++;
            }
        }

        await db.SaveChangesAsync(ct);
        return new(settled, cancelled, ambiguous);
    }

    private bool SameAmount(CardTransaction p, CardTransaction c)
    {
        if (p.Amount == c.Amount)
            return true;
        return p.OrigAmount is { } orig && orig == c.OrigAmount && p.OrigCurrency == c.OrigCurrency
            && Math.Abs(c.Amount - p.Amount) <= _o.FxTolerance * p.Amount;
    }

    /// <summary>Provizyonda hesaplanan ya da kullanıcının verdiği kategori kesin satıra taşınır; kesin satırda kullanıcı kategorisi varsa o kalır.</summary>
    private static void MoveCategory(CardTransaction p, CardTransaction c)
    {
        if (p.CategoryId is null || c.CategorySource == CategorySource.User)
            return;
        if (c.CategoryId is null || p.CategorySource == CategorySource.User)
        {
            (c.CategoryId, c.CategorySource, c.CategoryConfidence, c.CategoryReason, c.CategoryLowConfidence) =
                (p.CategoryId, p.CategorySource, p.CategoryConfidence, p.CategoryReason, p.CategoryLowConfidence);
            c.MerchantId ??= p.MerchantId;
        }
    }
}
