using System.Buffers.Text;
using System.Data.SqlTypes;
using System.Text;
using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Transactions;

public sealed record CategoryRefDto(int Id, string Slug, string Name);

/// <param name="Amount">Her zaman pozitif; yön <paramref name="Direction"/>.</param>
/// <param name="Direction">out (hesapta B borç / kartta B harcama) · in (A) · neutral (N).</param>
/// <param name="CategorySource">rule · ml · user · null (henüz kategorize edilmedi).</param>
public sealed record TransactionDto(
    Guid Id,
    string Source,
    Guid SourceId,
    string BankName,
    string SourceName,
    DateTimeOffset OccurredAt,
    decimal Amount,
    string Currency,
    string Direction,
    string Description,
    string? MerchantName,
    CategoryRefDto? Category,
    string? CategorySource,
    int? InstallmentCount);

public sealed record TransactionPageDto(IReadOnlyList<TransactionDto> Items, string? NextCursor);

public static class TransactionSource
{
    public const string Account = "account";
    public const string Card = "card";
}

/// <summary>
/// Hesap ve kart hareketleri tek listede, en yeni önce, keyset (cursor) sayfalı.
/// Banka kartı (kartTipi B) hareketleri listelenmez: aynı harcama hesap hareketinde
/// zaten var (CLAUDE.md: "banka kartı harcamaları sadece hesap hareketlerinden okunur").
/// </summary>
public sealed record ListTransactionsQuery(
    Guid UserId,
    string? Source = null,
    Guid? SourceId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int? CategoryId = null,
    string? Q = null,
    string? Cursor = null,
    int Limit = 50) : IRequest<TransactionPageDto>;

public sealed class ListTransactionsValidator : AbstractValidator<ListTransactionsQuery>
{
    public ListTransactionsValidator()
    {
        RuleFor(x => x.Limit).InclusiveBetween(1, 100);
        RuleFor(x => x.Source).Must(s => s is null or TransactionSource.Account or TransactionSource.Card)
            .WithMessage("source 'account' veya 'card' olmalı.");
        RuleFor(x => x.Source).NotNull().When(x => x.SourceId is not null)
            .WithMessage("sourceId için source da verilmeli.");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).When(x => x.From is not null && x.To is not null)
            .WithMessage("to, from'dan önce olamaz.");
        RuleFor(x => x.Q).MaximumLength(100);
    }
}

public sealed class ListTransactionsHandler(IAppDbContext db) : IRequestHandler<ListTransactionsQuery, TransactionPageDto>
{
    public async Task<TransactionPageDto> Handle(ListTransactionsQuery r, CancellationToken ct)
    {
        var cursor = r.Cursor is null ? (Cursor?)null : Cursor.Decode(r.Cursor);
        var take = r.Limit + 1;

        var rows = new List<TransactionRow>();
        if (r.Source is null or TransactionSource.Account)
            rows.AddRange(await PageAsync(Filter(TransactionRows.Accounts(db, r.UserId), r), cursor, take, ct));
        if (r.Source is null or TransactionSource.Card)
            rows.AddRange(await PageAsync(Filter(TransactionRows.Cards(db, r.UserId), r), cursor, take, ct));

        var ordered = rows.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => new SqlGuid(x.Id)).Take(take).ToList();
        var hasMore = ordered.Count > r.Limit;
        var page = ordered.Take(r.Limit).ToList();

        return new TransactionPageDto(
            page.Select(TransactionRows.ToDto).ToList(),
            hasMore ? new Cursor(page[^1].OccurredAt, page[^1].Id).Encode() : null);
    }

    private static IQueryable<TransactionRow> Filter(IQueryable<TransactionRow> q, ListTransactionsQuery r)
    {
        if (r.SourceId is { } sourceId)
            q = q.Where(x => x.SourceId == sourceId);
        if (r.From is { } from)
        {
            var start = LocalCalendar.StartOf(from);
            q = q.Where(x => x.OccurredAt >= start);
        }
        if (r.To is { } to)
        {
            var end = LocalCalendar.StartOf(to.AddDays(1));
            q = q.Where(x => x.OccurredAt < end);
        }
        if (r.CategoryId is { } categoryId)
            q = q.Where(x => x.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(r.Q))
        {
            var term = r.Q.Trim();
            q = q.Where(x => x.Description.Contains(term) || (x.MerchantName != null && x.MerchantName.Contains(term)));
        }
        return q;
    }

    /// <summary>
    /// Keyset: (occurredAt desc, id desc). SQL Server <c>uniqueidentifier</c>'ı .NET'ten farklı
    /// sıraladığı için aynı andaki kayıtlar bellekte <see cref="SqlGuid"/> ile ayıklanır.
    /// </summary>
    private static async Task<List<TransactionRow>> PageAsync(IQueryable<TransactionRow> q, Cursor? cursor, int take, CancellationToken ct)
    {
        if (cursor is not { } c)
            return await q.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Take(take).ToListAsync(ct);

        var ties = (await q.Where(x => x.OccurredAt == c.At).ToListAsync(ct))
            .Where(x => new SqlGuid(x.Id).CompareTo(new SqlGuid(c.Id)) < 0)
            .OrderByDescending(x => new SqlGuid(x.Id))
            .Take(take);
        var older = await q.Where(x => x.OccurredAt < c.At)
            .OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id).Take(take).ToListAsync(ct);
        return [.. ties, .. older];
    }
}

/// <summary>Opak sayfa imleci: son öğenin zamanı + id'si.</summary>
internal readonly record struct Cursor(DateTimeOffset At, Guid Id)
{
    public string Encode() => Base64Url.EncodeToString(Encoding.UTF8.GetBytes($"{At.UtcTicks}:{Id:N}"));

    public static Cursor Decode(string value)
    {
        try
        {
            var parts = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(value)).Split(':');
            return new Cursor(new DateTimeOffset(long.Parse(parts[0]), TimeSpan.Zero), Guid.ParseExact(parts[1], "N"));
        }
        catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException or ArgumentException)
        {
            throw AppProblemException.BadRequest("invalid_cursor", "Sayfa imleci geçersiz.");
        }
    }
}

public sealed record ListCategoriesQuery : IRequest<IReadOnlyList<CategoryDto>>;

public sealed record CategoryDto(int Id, string Slug, string Name, bool IsIncome);

public sealed class ListCategoriesHandler(IAppDbContext db) : IRequestHandler<ListCategoriesQuery, IReadOnlyList<CategoryDto>>
{
    public async Task<IReadOnlyList<CategoryDto>> Handle(ListCategoriesQuery request, CancellationToken ct) =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new CategoryDto(c.Id, c.Slug, c.NameTr, c.IsIncome))
            .ToListAsync(ct);
}
