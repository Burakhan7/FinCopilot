using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;

namespace FinCopilot.Application.Transactions;

/// <summary>Hesap ve kart hareketlerinin ortak şekli (EF sorgusunda üye ataması ile).</summary>
public sealed class TransactionRow
{
    public Guid Id { get; init; }
    public required string Source { get; init; }
    public Guid SourceId { get; init; }
    public required string BankName { get; init; }
    public string? SourceShortName { get; init; }
    public string? CardLastDigits { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
    public decimal Amount { get; init; }
    public required string Currency { get; init; }
    public required string RawDirection { get; init; }
    public required string Description { get; init; }
    public Guid? MerchantId { get; init; }
    public string? MerchantName { get; init; }
    public int? CategoryId { get; init; }
    public string? CategorySlug { get; init; }
    public string? CategoryName { get; init; }
    public bool CategoryIsIncome { get; init; }
    public string? CategorySource { get; init; }
    public int InstallmentCount { get; init; }
    public string? IslTur { get; init; }
    public string? IslAmc { get; init; }
}

public static class TransactionRows
{
    /// <summary>Kullanıcının aktif hesaplarının hareketleri.</summary>
    public static IQueryable<TransactionRow> Accounts(IAppDbContext db, Guid userId) =>
        from t in db.Transactions
        join a in db.Accounts on t.AccountId equals a.Id
        join b in db.Banks on a.HhsKod equals b.HhsKod
        join c in db.Categories on t.CategoryId equals c.Id into cg
        from c in cg.DefaultIfEmpty()
        join m in db.Merchants on t.MerchantId equals m.Id into mg
        from m in mg.DefaultIfEmpty()
        where a.UserId == userId && a.IsActive
        select new TransactionRow
        {
            Id = t.Id,
            Source = TransactionSource.Account,
            SourceId = a.Id,
            BankName = b.Name,
            SourceShortName = a.KisaAd ?? a.UrunAdi,
            OccurredAt = t.OccurredAt,
            Amount = t.Amount,
            Currency = t.Currency,
            RawDirection = t.Direction,
            Description = t.DescriptionRaw ?? t.OhkMsj ?? t.CounterpartyName ?? "",
            MerchantId = t.MerchantId,
            MerchantName = m == null ? null : m.DisplayName,
            CategoryId = t.CategoryId,
            CategorySlug = c == null ? null : c.Slug,
            CategoryName = c == null ? null : c.NameTr,
            CategoryIsIncome = c != null && c.IsIncome,
            CategorySource = t.CategorySource,
            InstallmentCount = 1,
            IslTur = t.IslTur,
            IslAmc = t.IslAmc,
        };

    /// <summary>
    /// Kullanıcının aktif kredi / ön ödemeli kartlarının hareketleri. Banka kartı (B) hariç:
    /// o harcamalar hesap hareketinde zaten var.
    /// </summary>
    public static IQueryable<TransactionRow> Cards(IAppDbContext db, Guid userId) =>
        from t in db.CardTransactions
        join k in db.Cards on t.CardId equals k.Id
        join b in db.Banks on k.HhsKod equals b.HhsKod
        join c in db.Categories on t.CategoryId equals c.Id into cg
        from c in cg.DefaultIfEmpty()
        join m in db.Merchants on t.MerchantId equals m.Id into mg
        from m in mg.DefaultIfEmpty()
        where k.UserId == userId && k.IsActive && k.KartTipi != CardTypes.Debit
        select new TransactionRow
        {
            Id = t.Id,
            Source = TransactionSource.Card,
            SourceId = k.Id,
            BankName = b.Name,
            SourceShortName = k.UrunAdi,
            CardLastDigits = k.SonNo,
            OccurredAt = t.OccurredAt,
            Amount = t.Amount,
            Currency = t.Currency,
            RawDirection = t.Direction,
            Description = t.DescriptionRaw ?? t.MerchantRaw ?? "",
            MerchantId = t.MerchantId,
            MerchantName = m == null ? null : m.DisplayName,
            CategoryId = t.CategoryId,
            CategorySlug = c == null ? null : c.Slug,
            CategoryName = c == null ? null : c.NameTr,
            CategoryIsIncome = c != null && c.IsIncome,
            CategorySource = t.CategorySource,
            InstallmentCount = t.InstallmentCount,
            IslTur = t.IslTuru,
        };

    public static string Direction(string raw) => raw switch
    {
        "B" => "out",
        "A" => "in",
        _ => "neutral",
    };

    public static TransactionDto ToDto(TransactionRow r) => new(
        r.Id,
        r.Source,
        r.SourceId,
        r.BankName,
        r.Source == TransactionSource.Card
            ? $"{r.SourceShortName ?? "Kart"}{(r.CardLastDigits is null ? "" : $" •••• {r.CardLastDigits}")}"
            : r.SourceShortName ?? "Hesap",
        r.OccurredAt,
        Math.Abs(r.Amount),
        r.Currency,
        Direction(r.RawDirection),
        r.Description,
        r.MerchantName,
        r.CategoryId is { } id ? new CategoryRefDto(id, r.CategorySlug!, r.CategoryName!) : null,
        r.CategorySource,
        r.InstallmentCount > 1 ? r.InstallmentCount : null);
}

/// <summary>ÖHVPS kartTipi.</summary>
public static class CardTypes
{
    public const string Debit = "B";
    public const string Credit = "K";
    public const string Prepaid = "P";
}
