using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.BankData;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Analytics;

public sealed record AccountPosition(Account Account, string BankName, BalanceSnapshot? Balance)
{
    public string DisplayName => Account.KisaAd ?? Account.UrunAdi ?? "Hesap";
}

public sealed record CardPosition(Card Card, string BankName, CardStatement? Statement)
{
    public string DisplayName => Card.UrunAdi ?? "Kredi kartı";
}

/// <summary>Kullanıcının şu anki durumu: hesapların son bakiyesi, kredi kartlarının son ekstresi.</summary>
public sealed class FinancialPosition(IAppDbContext db)
{
    public async Task<IReadOnlyList<AccountPosition>> AccountsAsync(Guid userId, CancellationToken ct) =>
        (await (
            from a in db.Accounts.AsNoTracking()
            join b in db.Banks on a.HhsKod equals b.HhsKod
            where a.UserId == userId && a.IsActive
            orderby b.Name, a.KisaAd
            select new
            {
                Account = a,
                BankName = b.Name,
                Balance = db.BalanceSnapshots.Where(s => s.AccountId == a.Id).OrderByDescending(s => s.BkyZmn).FirstOrDefault(),
            }).ToListAsync(ct))
        .Select(x => new AccountPosition(x.Account, x.BankName, x.Balance))
        .ToList();

    /// <summary>Aktif kredi kartları (banka ve ön ödemeli kartların borcu/ekstresi olmaz).</summary>
    public async Task<IReadOnlyList<CardPosition>> CreditCardsAsync(Guid userId, CancellationToken ct) =>
        (await (
            from k in db.Cards.AsNoTracking()
            join b in db.Banks on k.HhsKod equals b.HhsKod
            where k.UserId == userId && k.IsActive && k.KartTipi == CardTypes.Credit
            orderby b.Name, k.UrunAdi
            select new
            {
                Card = k,
                BankName = b.Name,
                Statement = db.CardStatements.Where(s => s.CardId == k.Id).OrderByDescending(s => s.StatementDate).FirstOrDefault(),
            }).ToListAsync(ct))
        .Select(x => new CardPosition(x.Card, x.BankName, x.Statement))
        .ToList();
}
