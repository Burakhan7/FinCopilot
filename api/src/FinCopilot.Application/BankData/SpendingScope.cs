using FinCopilot.Application.Abstractions;
using FinCopilot.Domain.BankData;

namespace FinCopilot.Application.BankData;

/// <summary>
/// Toplamlara, harcama dağılımına ve son işlemlere giren hareketlerin tek tanımı (çift sayım olmasın diye).
/// <list type="bullet">
/// <item>Hesap hareketlerinin hepsi: banka kartı harcamasının kaydı hesaptaki <c>UYE_ISYERI_ISLEMLERI</c> satırıdır (2b).</item>
/// <item>Kart hareketlerinden yalnız kredi/ön ödemeli kartınkiler; banka kartı 09 satırı yalnız bilgi kaynağıdır.
/// Kesinleşmiş provizyon (yerine kesin satır geldi) ve iptal edilen provizyon girmez (D1).</item>
/// </list>
/// </summary>
public static class SpendingScope
{
    public static IQueryable<Transaction> AccountRows(IAppDbContext db, Guid userId) =>
        from t in db.Transactions
        join a in db.Accounts on t.AccountId equals a.Id
        where a.UserId == userId && a.IsActive
        select t;

    public static IQueryable<CardTransaction> CardRows(IAppDbContext db, Guid userId) =>
        from m in db.CardTransactions
        join c in db.Cards on m.CardId equals c.Id
        where c.UserId == userId && c.IsActive && c.KartTipi != "B"
              && m.Status != CardTransactionStatus.Settled && m.Status != CardTransactionStatus.Cancelled
        select m;
}
