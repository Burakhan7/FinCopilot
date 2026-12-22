using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Enrichment;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Transactions;

/// <param name="From">TR takvim günü (dahil); yoksa içinde bulunulan ayın 1'i.</param>
/// <param name="To">TR takvim günü (dahil); yoksa bugün.</param>
/// <param name="GroupBy">category / merchant / bank</param>
public sealed record GetSpendingBreakdownQuery(Guid UserId, DateOnly? From = null, DateOnly? To = null, string GroupBy = "category")
    : IRequest<SpendingBreakdownDto>;

/// <param name="Amount">Net harcama (iadeler düşülmüş).</param>
/// <param name="Percent">Toplamın yüzdesi (bir ondalık).</param>
/// <param name="Count">Harcama satırı sayısı (iadeler hariç).</param>
/// <param name="PendingAmount">Kesinleşmemiş provizyon tutarı (D1; <see cref="Amount"/>'a dahil).</param>
/// <param name="RefundAmount">Düşülen iade tutarı (artı sayı).</param>
/// <param name="LowConfidenceShare">Tahmini (lowConfidence) satırların harcamadaki payı (0–1).</param>
/// <param name="Children">category'de alt kategoriler (fatura → elektrik, doğalgaz…); üst satır tutarı bunları içerir.</param>
public sealed record SpendingGroupDto(
    string Key, string Name, string? Icon, decimal Amount, decimal Percent, int Count, decimal PendingAmount,
    decimal RefundAmount, decimal LowConfidenceShare, IReadOnlyList<SpendingGroupDto> Children);

public sealed record SpendingPeriodDto(DateOnly From, DateOnly To, decimal Total);

public sealed record CurrencyTotalDto(string Currency, decimal Total, int Count);

/// <param name="Currency">Tutarların para birimi (TRY). Kart hareketleri bankanın TL karşılığıyla; TL olmayan hesaplardaki
/// harcamalar kur dönüşümü olmadan <see cref="OtherCurrencies"/>'de.</param>
/// <param name="ChangePercent">Önceki döneme göre değişim (%); önceki dönem 0 ise null.</param>
/// <param name="Groups">Tutara göre azalan; category'de kategorisiz satırlar <c>key = "uncategorized"</c> ayrı grupta (en sonda).</param>
public sealed record SpendingBreakdownDto(
    DateOnly From, DateOnly To, string GroupBy, string Currency, decimal Total, decimal PendingTotal, decimal RefundTotal,
    SpendingPeriodDto Previous, decimal? ChangePercent, IReadOnlyList<SpendingGroupDto> Groups, IReadOnlyList<CurrencyTotalDto> OtherCurrencies);

public sealed class GetSpendingBreakdownValidator : AbstractValidator<GetSpendingBreakdownQuery>
{
    public GetSpendingBreakdownValidator()
    {
        RuleFor(x => x.GroupBy).Must(g => g is "category" or "merchant" or "bank").WithMessage("groupBy category, merchant ya da bank olmalı.");
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To).WithMessage("from, to'dan sonra olamaz.");
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.To.Value.DayNumber - x.From.Value.DayNumber <= 366)
            .WithMessage("Aralık en fazla 1 yıl olabilir.");
    }
}

/// <summary>
/// Harcama dağılımı (İP4-6): satırlar <see cref="SpendingScope.Expenses"/> (transfer, kendi hesapları arası ve KK ödemesi
/// hariç; taksitte yalnız dönem taksiti; eşleşen iade orijinal alışverişin döneminde eksi; bekleyen provizyon dahil ve
/// ayrıca gösterilir; kategorisizler ayrı grupta, D12).
/// </summary>
public sealed class GetSpendingBreakdownHandler(IAppDbContext db, TimeProvider clock)
    : IRequestHandler<GetSpendingBreakdownQuery, SpendingBreakdownDto>
{
    public const string Try = "TRY", Uncategorized = "uncategorized";

    public async Task<SpendingBreakdownDto> Handle(GetSpendingBreakdownQuery r, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TurkeyTime.Offset).DateTime);
        var to = r.To ?? today;
        var from = r.From ?? new DateOnly(to.Year, to.Month, 1);
        var (prevFrom, prevTo) = PreviousPeriod(from, to);

        var (windowStart, windowEnd) = (Start(prevFrom), Start(to.AddDays(1)));
        var entries = await SpendingScope.Expenses(db, r.UserId)
            .Where(e => e.At >= windowStart && e.At < windowEnd).ToListAsync(ct);
        var current = entries.Where(e => e.At >= Start(from)).ToList();
        var tl = current.Where(e => e.Currency == Try).ToList();
        var previousTotal = entries.Where(e => e.At < Start(from) && e.Currency == Try).Sum(e => e.Amount);
        var total = tl.Sum(e => e.Amount);

        var groups = r.GroupBy switch
        {
            "merchant" => await ByMerchantAsync(tl, total, ct),
            "bank" => await ByBankAsync(tl, total, ct),
            _ => ByCategory(tl, total),
        };
        return new SpendingBreakdownDto(from, to, r.GroupBy, Try, total, tl.Where(e => e.IsPending).Sum(e => e.Amount),
            -tl.Where(e => e.IsRefund).Sum(e => e.Amount), new SpendingPeriodDto(prevFrom, prevTo, previousTotal),
            previousTotal == 0 ? null : Math.Round((total - previousTotal) / previousTotal * 100, 1),
            groups,
            current.Where(e => e.Currency != Try).GroupBy(e => e.Currency)
                .Select(g => new CurrencyTotalDto(g.Key, g.Sum(e => e.Amount), g.Count(e => !e.IsRefund))).OrderBy(c => c.Currency).ToList());
    }

    /// <summary>Ay başından başlayan aralıkta önceki ayın aynı günleri (ay sonu kırpılır); diğerlerinde eşit uzunlukta önceki aralık.</summary>
    public static (DateOnly From, DateOnly To) PreviousPeriod(DateOnly from, DateOnly to)
    {
        if (from.Day == 1 && to.Year == from.Year && to.Month == from.Month)
        {
            var prevFrom = from.AddMonths(-1);
            var last = prevFrom.AddMonths(1).AddDays(-1);
            var prevTo = prevFrom.AddDays(to.Day - 1);
            return (prevFrom, prevTo > last ? last : prevTo);
        }
        var days = to.DayNumber - from.DayNumber + 1;
        return (from.AddDays(-days), from.AddDays(-1));
    }

    private static DateTimeOffset Start(DateOnly day) => new(day.Year, day.Month, day.Day, 0, 0, 0, TurkeyTime.Offset);

    private static SpendingGroupDto Group(string key, string name, string? icon, List<SpendingEntry> rows, decimal total,
        IReadOnlyList<SpendingGroupDto>? children = null)
    {
        var amount = rows.Sum(e => e.Amount);
        var spent = rows.Where(e => !e.IsRefund).Sum(e => e.Amount);
        return new SpendingGroupDto(key, name, icon, amount, total == 0 ? 0 : Math.Round(amount / total * 100, 1),
            rows.Count(e => !e.IsRefund), rows.Where(e => e.IsPending).Sum(e => e.Amount), -rows.Where(e => e.IsRefund).Sum(e => e.Amount),
            spent == 0 ? 0 : Math.Round(rows.Where(e => e.LowConfidence && !e.IsRefund).Sum(e => e.Amount) / spent, 4),
            children ?? []);
    }

    private static IReadOnlyList<SpendingGroupDto> ByCategory(List<SpendingEntry> rows, decimal total)
    {
        Category? Top(int id) { var c = CategoryCatalog.All.First(x => x.Id == id); return c.ParentId is { } p ? CategoryCatalog.All.First(x => x.Id == p) : c; }

        var groups = rows.Where(e => e.CategoryId is not null).GroupBy(e => Top(e.CategoryId!.Value)!)
            .Select(g =>
            {
                var children = g.Where(e => e.CategoryId != g.Key.Id).GroupBy(e => e.CategoryId!.Value)
                    .Select(c => { var k = CategoryCatalog.All.First(x => x.Id == c.Key); return Group(k.Slug, k.NameTr, k.Icon, c.ToList(), total); })
                    .OrderByDescending(c => c.Amount).ToList();
                return Group(g.Key.Slug, g.Key.NameTr, g.Key.Icon, g.ToList(), total, children);
            })
            .OrderByDescending(g => g.Amount).ToList();
        var none = rows.Where(e => e.CategoryId is null).ToList();
        if (none.Count > 0) groups.Add(Group(Uncategorized, "Kategorisiz", "help_outline", none, total));
        return groups;
    }

    private async Task<IReadOnlyList<SpendingGroupDto>> ByMerchantAsync(List<SpendingEntry> rows, decimal total, CancellationToken ct)
    {
        var ids = rows.Where(e => e.MerchantId is not null).Select(e => e.MerchantId!.Value).Distinct().ToList();
        var names = await db.Merchants.Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.DisplayName, ct);
        // İşyeri listesinde olmayanlar normalize adla gruplanır (şube/il ekleri aynı işyeri sayılır).
        return rows.GroupBy(e => e.MerchantId is { } id ? $"m:{id}" : $"n:{DescriptionNormalizer.Normalize(e.MerchantName)}")
            .Select(g =>
            {
                var first = g.First();
                var name = first.MerchantId is { } id && names.TryGetValue(id, out var n) ? n : first.MerchantName ?? "Bilinmeyen";
                return Group(g.Key, name, null, g.ToList(), total);
            })
            .OrderByDescending(g => g.Amount).ToList();
    }

    private async Task<IReadOnlyList<SpendingGroupDto>> ByBankAsync(List<SpendingEntry> rows, decimal total, CancellationToken ct)
    {
        var banks = await db.Banks.ToDictionaryAsync(b => b.HhsKod, b => b.Name, ct);
        return rows.GroupBy(e => e.HhsKod)
            .Select(g => Group(g.Key, banks.GetValueOrDefault(g.Key) ?? g.Key, null, g.ToList(), total))
            .OrderByDescending(g => g.Amount).ToList();
    }
}
