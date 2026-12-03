using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Domain.BankData;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Transactions;

public static class CategorySources
{
    public const string Rule = "rule";
    public const string Ml = "ml";
    public const string User = "user";
}

/// <summary>
/// Kullanıcının kategori düzeltmesi (ML için etiket). <paramref name="ApplyToMerchant"/>: aynı
/// işyerinin kullanıcıya ait geçmiş işlemleri de düzeltilir. Gelecek işlemlere uygulanması
/// kategorizasyon motoruna bağlı (⚖ #3, henüz yok).
/// </summary>
public sealed record SetTransactionCategoryCommand(Guid UserId, Guid TransactionId, int CategoryId, bool ApplyToMerchant)
    : IRequest<TransactionDto>;

public sealed class SetTransactionCategoryValidator : AbstractValidator<SetTransactionCategoryCommand>
{
    public SetTransactionCategoryValidator() => RuleFor(x => x.CategoryId).GreaterThan(0);
}

public sealed class SetTransactionCategoryHandler(IAppDbContext db) : IRequestHandler<SetTransactionCategoryCommand, TransactionDto>
{
    public async Task<TransactionDto> Handle(SetTransactionCategoryCommand r, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == r.CategoryId, ct))
            throw AppProblemException.BadRequest("category_not_found", "Kategori bulunamadı.");

        var accountTx = await (
            from t in db.Transactions
            join a in db.Accounts on t.AccountId equals a.Id
            where t.Id == r.TransactionId && a.UserId == r.UserId
            select t).FirstOrDefaultAsync(ct);
        var cardTx = accountTx is not null ? null : await (
            from t in db.CardTransactions
            join k in db.Cards on t.CardId equals k.Id
            where t.Id == r.TransactionId && k.UserId == r.UserId && k.KartTipi != CardTypes.Debit
            select t).FirstOrDefaultAsync(ct);

        Guid? merchantId;
        if (accountTx is not null)
        {
            Apply(accountTx);
            merchantId = accountTx.MerchantId;
        }
        else if (cardTx is not null)
        {
            Apply(cardTx);
            merchantId = cardTx.MerchantId;
        }
        else
        {
            throw new AppProblemException(404, "transaction_not_found", "İşlem bulunamadı.");
        }

        if (r.ApplyToMerchant && merchantId is { } mid)
        {
            var sameAccount = await (
                from t in db.Transactions
                join a in db.Accounts on t.AccountId equals a.Id
                where a.UserId == r.UserId && t.MerchantId == mid
                select t).ToListAsync(ct);
            var sameCard = await (
                from t in db.CardTransactions
                join k in db.Cards on t.CardId equals k.Id
                where k.UserId == r.UserId && t.MerchantId == mid
                select t).ToListAsync(ct);
            sameAccount.ForEach(Apply);
            sameCard.ForEach(Apply);
        }

        await db.SaveChangesAsync(ct);

        var source = accountTx is not null
            ? TransactionRows.Accounts(db, r.UserId)
            : TransactionRows.Cards(db, r.UserId);
        var row = await source.FirstOrDefaultAsync(x => x.Id == r.TransactionId, ct)
            ?? throw new AppProblemException(404, "transaction_not_found", "İşlem bulunamadı.");
        return TransactionRows.ToDto(row);

        void Apply(ICategorizable t)
        {
            t.CategoryId = r.CategoryId;
            t.CategorySource = CategorySources.User;
            t.CategoryConfidence = 1m;
        }
    }
}
