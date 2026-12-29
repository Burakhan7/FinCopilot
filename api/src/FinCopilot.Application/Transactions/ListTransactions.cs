using System.Globalization;
using System.Text;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Common;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Transactions;

/// <param name="From">TR takvim günü (dahil).</param>
/// <param name="To">TR takvim günü (dahil).</param>
/// <param name="Category">Kategori kimliği; üst kategoride alt kategoriler de gelir.</param>
/// <param name="Q">İşyeri adı, karşı taraf ya da açıklamada geçen metin.</param>
/// <param name="Cursor">Önceki sayfanın <c>nextCursor</c>'ı (opak).</param>
public sealed record ListTransactionsQuery(
    Guid UserId, DateOnly? From = null, DateOnly? To = null, int? Category = null, Guid? AccountId = null, Guid? CardId = null,
    bool? LowConfidence = null, bool? Uncategorized = null, string? Q = null, string? Cursor = null, int Limit = ListTransactionsQuery.DefaultLimit)
    : IRequest<TransactionPageDto>
{
    public const int DefaultLimit = 50, MaxLimit = 200;
}

public sealed record TransactionPageDto(IReadOnlyList<TransactionDto> Items, string? NextCursor);

public sealed record CategoryRefDto(int Id, string Slug, string Name, string? Icon, int? ParentId);

public sealed record InstallmentDto(int No, int Count, decimal? Total, string Label);

public sealed record TransactionRefDto(string Kind, Guid Id);

/// <summary>Hesap ya da kart hareketi (birleşik liste).</summary>
/// <param name="Kind">account / card</param>
/// <param name="MerchantName">Temiz işyeri adı (2b/ayrıştırıcı ya da işyeri listesi); yoksa null.</param>
/// <param name="Title">Gösterim adı: işyeri adı, yoksa karşı taraf, yoksa banka metni.</param>
/// <param name="IsTransfer">Transfer niteliğinde (KK ödemesi, kendi hesapları arası, kişi transferi): harcamaya girmez.</param>
/// <param name="SpendingAmount">Harcama dağılımına giren tutar (iade eksi); girmiyorsa null.</param>
/// <param name="SpendingAt">Dağılımda sayıldığı an (iadede orijinal alışverişin tarihi).</param>
/// <param name="CategoryEvidence">Yalnız <c>fusion</c>'da: kararı veren kanıt türleri (<see cref="Enrichment.CategoryEvidence"/>); diğerlerinde null.</param>
public sealed record TransactionDto(
    string Kind, Guid Id, Guid? AccountId, Guid? CardId, string BankCode, DateTimeOffset OccurredAt,
    decimal Amount, string Currency, string Direction, string? Description, string? MerchantName, string Title,
    CategoryRefDto? Category, [property: ValuesFrom(typeof(CategorySource))] string? CategorySource, decimal? CategoryConfidence, string? CategoryReason,
    [property: ValuesFrom(typeof(Enrichment.CategoryEvidence))] IReadOnlyList<string>? CategoryEvidence, bool LowConfidence,
    string? Mcc, bool IsTransfer, decimal? SpendingAmount, DateTimeOffset SpendingAt, bool IsProvisional,
    InstallmentDto? Installment, bool IsRefund, TransactionRefDto? RefundOf, Guid? RecurringItemId);

/// <summary>EF birleşimi (UNION ALL) için iki kaynağın ortak satırı.</summary>
internal sealed class TransactionRow
{
    public string Kind { get; init; } = "";
    public Guid Id { get; init; }
    public Guid? AccountId { get; init; }
    public Guid? CardId { get; init; }
    public string HhsKod { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = "";
    public string Direction { get; init; } = "";
    public string? DescriptionRaw { get; init; }
    public string? MerchantNameClean { get; init; }
    public string? CounterpartyName { get; init; }
    public string? IslTur { get; init; }
    public Guid? MerchantId { get; init; }
    public string? MerchantDisplayName { get; init; }
    public int? CategoryId { get; init; }
    public string? CategorySource { get; init; }
    public decimal? CategoryConfidence { get; init; }
    public string? CategoryReason { get; init; }
    public bool CategoryLowConfidence { get; init; }
    public string? Mcc { get; init; }
    public bool IsPending { get; init; }
    public int InstallmentCount { get; init; }
    public int? InstallmentPeriod { get; init; }
    public decimal? TotalInstallmentAmount { get; init; }
    public Guid? RefundOfId { get; init; }
    public DateTimeOffset? SpendingAt { get; init; }
    public Guid? RecurringItemId { get; init; }
}

public sealed class ListTransactionsValidator : AbstractValidator<ListTransactionsQuery>
{
    public ListTransactionsValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, ListTransactionsQuery.MaxLimit);
        RuleFor(x => x).Must(x => x.From is null || x.To is null || x.From <= x.To).WithMessage("from, to'dan sonra olamaz.");
        RuleFor(x => x.Category).Must(c => c is null || CategoryCatalog.All.Any(k => k.Id == c)).WithMessage("Bilinmeyen kategori.");
        RuleFor(x => x.Q).MaximumLength(100);
        RuleFor(x => x).Must(x => x.AccountId is null || x.CardId is null).WithMessage("accountId ve cardId birlikte verilemez.");
    }
}

/// <summary>
/// İşlem listesi (İP4-6): satır kümesi toplamlarla aynı tanımdan (<see cref="SpendingScope.AccountRows"/> +
/// <see cref="SpendingScope.CardRows"/>; banka kartı 09 satırı, kesinleşmiş ve iptal provizyon yok). Sıralama
/// <c>occurredAt DESC, kind DESC, id DESC</c>; imleç (keyset) sayesinde senkronla yeni satır gelince sayfa kaymaz.
/// </summary>
public sealed class ListTransactionsHandler(IAppDbContext db) : IRequestHandler<ListTransactionsQuery, TransactionPageDto>
{
    public async Task<TransactionPageDto> Handle(ListTransactionsQuery r, CancellationToken ct)
    {
        var rows = Rows(db, r.UserId);
        if (r.From is { } from) { var f = Start(from); rows = rows.Where(x => x.OccurredAt >= f); }
        if (r.To is { } to) { var t = Start(to.AddDays(1)); rows = rows.Where(x => x.OccurredAt < t); }
        if (r.Category is { } category)
        {
            var ids = CategoryCatalog.All.Where(c => c.Id == category || c.ParentId == category).Select(c => (int?)c.Id).ToList();
            rows = rows.Where(x => ids.Contains(x.CategoryId));
        }
        if (r.AccountId is { } accountId) rows = rows.Where(x => x.AccountId == accountId);
        if (r.CardId is { } cardId) rows = rows.Where(x => x.CardId == cardId);
        if (r.LowConfidence is { } low) rows = rows.Where(x => x.CategoryLowConfidence == low);
        if (r.Uncategorized is { } none) rows = none ? rows.Where(x => x.CategoryId == null) : rows.Where(x => x.CategoryId != null);
        if (!string.IsNullOrWhiteSpace(r.Q))
        {
            var q = r.Q.Trim();
            rows = rows.Where(x => (x.MerchantNameClean != null && x.MerchantNameClean.Contains(q))
                                   || (x.MerchantDisplayName != null && x.MerchantDisplayName.Contains(q))
                                   || (x.CounterpartyName != null && x.CounterpartyName.Contains(q))
                                   || (x.DescriptionRaw != null && x.DescriptionRaw.Contains(q)));
        }
        if (r.Cursor is not null)
        {
            var c = TransactionCursor.Decode(r.Cursor);
            rows = rows.Where(x => x.OccurredAt < c.At
                                   || (x.OccurredAt == c.At && (string.Compare(x.Kind, c.Kind) < 0
                                       || (x.Kind == c.Kind && x.Id.CompareTo(c.Id) < 0))));
        }

        var page = await rows.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Kind).ThenByDescending(x => x.Id)
            .Take(r.Limit + 1).ToListAsync(ct);
        var more = page.Count > r.Limit;
        if (more) page.RemoveAt(page.Count - 1);
        var next = more ? TransactionCursor.Encode(page[^1].OccurredAt, page[^1].Kind, page[^1].Id) : null;
        return new TransactionPageDto(page.Select(ToDto).ToList(), next);
    }

    private static DateTimeOffset Start(DateOnly day) => new(day.Year, day.Month, day.Day, 0, 0, 0, TurkeyTime.Offset);

    internal static IQueryable<TransactionRow> Rows(IAppDbContext db, Guid userId) =>
        (from t in SpendingScope.AccountRows(db, userId)
         select new TransactionRow
         {
             Kind = "account", Id = t.Id, AccountId = t.AccountId, CardId = null,
             HhsKod = db.Accounts.Where(a => a.Id == t.AccountId).Select(a => a.HhsKod).First(),
             OccurredAt = t.OccurredAt, Amount = t.Amount, Currency = t.Currency, Direction = t.Direction,
             DescriptionRaw = t.DescriptionRaw, MerchantNameClean = t.MerchantNameClean, CounterpartyName = t.CounterpartyName,
             IslTur = t.IslTur, MerchantId = t.MerchantId,
             MerchantDisplayName = db.Merchants.Where(m => m.Id == t.MerchantId).Select(m => m.DisplayName).FirstOrDefault(),
             CategoryId = t.CategoryId, CategorySource = t.CategorySource, CategoryConfidence = t.CategoryConfidence,
             CategoryReason = t.CategoryReason, CategoryLowConfidence = t.CategoryLowConfidence, Mcc = t.Mcc,
             IsPending = false, InstallmentCount = 1, InstallmentPeriod = null, TotalInstallmentAmount = null,
             RefundOfId = t.RefundOfTransactionId, SpendingAt = t.SpendingAt, RecurringItemId = t.RecurringItemId,
         })
        .Concat(
            from m in SpendingScope.CardRows(db, userId)
            select new TransactionRow
            {
                Kind = "card", Id = m.Id, AccountId = null, CardId = m.CardId,
                HhsKod = db.Cards.Where(c => c.Id == m.CardId).Select(c => c.HhsKod).First(),
                OccurredAt = m.OccurredAt, Amount = m.Amount, Currency = m.Currency, Direction = m.Direction,
                DescriptionRaw = m.DescriptionRaw, MerchantNameClean = null, CounterpartyName = null,
                IslTur = null, MerchantId = m.MerchantId,
                MerchantDisplayName = db.Merchants.Where(x => x.Id == m.MerchantId).Select(x => x.DisplayName).FirstOrDefault(),
                CategoryId = m.CategoryId, CategorySource = m.CategorySource, CategoryConfidence = m.CategoryConfidence,
                CategoryReason = m.CategoryReason, CategoryLowConfidence = m.CategoryLowConfidence, Mcc = m.Mcc,
                IsPending = m.Status == CardTransactionStatus.Pending, InstallmentCount = m.InstallmentCount,
                InstallmentPeriod = m.InstallmentPeriod, TotalInstallmentAmount = m.TotalInstallmentAmount,
                RefundOfId = m.RefundOfCardTransactionId, SpendingAt = m.SpendingAt, RecurringItemId = m.RecurringItemId,
            });

    internal static TransactionDto ToDto(TransactionRow x)
    {
        var merchantName = x.MerchantNameClean ?? x.MerchantDisplayName;
        var category = x.CategoryId is { } id ? CategoryCatalog.All.First(c => c.Id == id) : null;
        var installment = x.InstallmentCount > 1
            ? new InstallmentDto(x.InstallmentPeriod ?? 1, x.InstallmentCount, x.TotalInstallmentAmount,
                $"{x.InstallmentPeriod ?? 1}/{x.InstallmentCount}")
            : null;
        return new TransactionDto(
            x.Kind, x.Id, x.AccountId, x.CardId, x.HhsKod, x.OccurredAt, x.Amount, x.Currency, x.Direction,
            x.DescriptionRaw, merchantName, merchantName ?? x.CounterpartyName ?? x.DescriptionRaw ?? x.IslTur ?? "İşlem",
            category is null ? null : new CategoryRefDto(category.Id, category.Slug, category.NameTr, category.Icon, category.ParentId),
            x.CategorySource, x.CategoryConfidence, x.CategoryReason, Enrichment.CategoryEvidence.Of(x.CategorySource, x.CategoryReason),
            x.CategoryLowConfidence, x.Mcc,
            SpendingScope.IsTransferCategory(x.CategoryId),
            SpendingScope.SpendingAmountOf(x.Direction, x.RefundOfId is not null, x.CategoryId, x.Amount),
            x.SpendingAt ?? x.OccurredAt, x.IsPending, installment,
            IsRefund: x.RefundOfId is not null || x.CategoryId == RefundCategoryId,
            x.RefundOfId is { } r ? new TransactionRefDto(x.Kind, r) : null, x.RecurringItemId);
    }

    private static readonly int RefundCategoryId = CategoryCatalog.IdOf("iade");
}

/// <param name="Kind">account / card</param>
public sealed record GetTransactionQuery(Guid UserId, string Kind, Guid Id) : IRequest<TransactionDto>;

/// <summary>
/// Tek hareket (W4 detay; iadeden asıl alışverişe geçiş): listeyle aynı satır kümesi (<see cref="ListTransactionsHandler.Rows"/>):
/// yalnız kullanıcının kendi satırı; banka kartı 09 satırı, kesinleşmiş ve iptal provizyon yok. Başkasının satırı ile
/// listede görünmeyen satır ayırt edilmez (ikisi de 404).
/// </summary>
public sealed class GetTransactionHandler(IAppDbContext db) : IRequestHandler<GetTransactionQuery, TransactionDto>
{
    public async Task<TransactionDto> Handle(GetTransactionQuery r, CancellationToken ct)
    {
        if (r.Kind is not ("account" or "card")) throw AppProblemException.NotFound("transaction_not_found", "İşlem bulunamadı.");
        var row = await ListTransactionsHandler.Rows(db, r.UserId).Where(x => x.Kind == r.Kind && x.Id == r.Id).FirstOrDefaultAsync(ct)
                  ?? throw AppProblemException.NotFound("transaction_not_found", "İşlem bulunamadı.");
        return ListTransactionsHandler.ToDto(row);
    }
}

/// <summary>Opak imleç: base64url("occurredAt ticks|offset dk|kind|id").</summary>
public static class TransactionCursor
{
    public sealed record Position(DateTimeOffset At, string Kind, Guid Id);

    public static string Encode(DateTimeOffset at, string kind, Guid id)
    {
        var raw = string.Join('|', at.UtcTicks.ToString(CultureInfo.InvariantCulture), kind, id.ToString("N"));
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static Position Decode(string cursor)
    {
        try
        {
            var b64 = cursor.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            var parts = Encoding.UTF8.GetString(Convert.FromBase64String(b64)).Split('|');
            if (parts.Length != 3 || parts[1] is not ("account" or "card")) throw new FormatException();
            var at = new DateTimeOffset(long.Parse(parts[0], CultureInfo.InvariantCulture), TimeSpan.Zero);
            return new Position(at, parts[1], Guid.ParseExact(parts[2], "N"));
        }
        catch (Exception e) when (e is FormatException or ArgumentException or OverflowException)
        {
            throw AppProblemException.BadRequest("invalid_cursor", "Geçersiz sayfa imleci.");
        }
    }
}

public sealed record CategoryNodeDto(int Id, string Slug, string Name, string? Icon, bool IsIncome, bool IsTransfer,
    IReadOnlyList<CategoryNodeDto> Children);

public sealed record ListCategoriesQuery : IRequest<IReadOnlyList<CategoryNodeDto>>;

/// <summary>K1 kategorileri, iki seviye, <c>sort_order</c> sırasıyla.</summary>
public sealed class ListCategoriesHandler : IRequestHandler<ListCategoriesQuery, IReadOnlyList<CategoryNodeDto>>
{
    public Task<IReadOnlyList<CategoryNodeDto>> Handle(ListCategoriesQuery request, CancellationToken ct)
    {
        CategoryNodeDto Node(Category c) => new(c.Id, c.Slug, c.NameTr, c.Icon, c.IsIncome, c.IsTransfer,
            CategoryCatalog.All.Where(x => x.ParentId == c.Id).OrderBy(x => x.SortOrder).Select(Node).ToList());
        IReadOnlyList<CategoryNodeDto> tree = CategoryCatalog.All.Where(c => c.ParentId is null).OrderBy(c => c.SortOrder).Select(Node).ToList();
        return Task.FromResult(tree);
    }
}
