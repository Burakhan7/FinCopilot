using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Common;
using FinCopilot.Application.Enrichment;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.BankData;
using FinCopilot.Domain.Enrichment;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.Analytics;

public sealed record PendingInstallment(Installment Installment, CardPosition Card, string Title);

/// <summary>Bir kullanıcının nakit akışı hesabı için gereken her şey (tek seferde yüklenir).</summary>
public sealed record CashflowContext(
    DateOnly Today,
    decimal Liquid,
    IReadOnlyList<AccountPosition> Accounts,
    IReadOnlyList<CardPosition> Cards,
    IReadOnlyList<RecurringItem> Recurring,
    IReadOnlyList<PendingInstallment> Installments,
    int? PaydayDay,
    decimal SpentToday);

public sealed record PaydayWindow(DateOnly Until, bool IsPayday, int DaysLeft, DateOnly LastSpendDay);

/// <summary>
/// Gelecek ödemeler, gelirler ve maaş günü. #2 <c>get_future_obligations</c>, #7 <c>forecast_cashflow</c>,
/// #8 <c>get_safe_to_spend</c>, #9 <c>simulate_new_expense</c> ve uyarı kuralları bunu kullanır.
/// Çift sayım kuralı: kartla ödenen tekrarlayan kalemler ve taksitler zaten kart borcunda olduğundan
/// ayrıca çıkış sayılmaz — kart ödemeleri ekstreden, henüz ekstreye girmemiş taksitler ayrı.
/// </summary>
public sealed class CashflowPlanner(IAppDbContext db, FinancialPosition position, TimeProvider clock)
{
    public async Task<CashflowContext> LoadAsync(Guid userId, CancellationToken ct)
    {
        var today = LocalCalendar.Today(clock);
        var accounts = await position.AccountsAsync(userId, ct);
        var cards = await position.CreditCardsAsync(userId, ct);
        var liquid = accounts.Where(a => a.Balance is { } b && b.ParaBirimi == FinanceMath.BaseCurrency).Sum(a => a.Balance!.BkyTtr);

        var recurring = await db.RecurringItems.AsNoTracking()
            .Where(r => r.UserId == userId && r.Status != RecurringStatus.Rejected)
            .ToListAsync(ct);

        var byCard = cards.Where(c => c.Statement is not null).ToDictionary(c => c.Card.Id);
        var cardIds = byCard.Keys.ToList();
        var installmentRows = await (
            from i in db.Installments.AsNoTracking()
            join t in db.CardTransactions on i.CardTransactionId equals t.Id
            where cardIds.Contains(i.CardId)
            select new { Installment = i, Merchant = t.MerchantRaw ?? t.DescriptionRaw }).ToListAsync(ct);
        var installments = installmentRows
            .Where(x => x.Installment.DueMonth > LocalCalendar.FirstOfMonth(byCard[x.Installment.CardId].Statement!.StatementDate))
            .Select(x => new PendingInstallment(x.Installment, byCard[x.Installment.CardId],
                $"{byCard[x.Installment.CardId].DisplayName} · {x.Merchant ?? "Taksit"} {x.Installment.InstallmentNo}/{x.Installment.TotalInstallments}"))
            .ToList();

        var (start, end) = LocalCalendar.Range(today, today);
        var spentAccount = await (
            from t in db.Transactions
            join a in db.Accounts on t.AccountId equals a.Id
            where a.UserId == userId && a.IsActive && t.Direction == "B" && t.Currency == FinanceMath.BaseCurrency
                  && t.OccurredAt >= start && t.OccurredAt < end
                  && (t.IslTur == null || !InternalMovements.IslTur.Contains(t.IslTur))
            select t.Amount).SumAsync(ct);
        var spentCard = await (
            from t in db.CardTransactions
            join k in db.Cards on t.CardId equals k.Id
            where k.UserId == userId && k.IsActive && k.KartTipi != CardTypes.Debit && t.Direction == "B"
                  && t.Currency == FinanceMath.BaseCurrency && t.OccurredAt >= start && t.OccurredAt < end
            select t.Amount).SumAsync(ct);

        var payday = await db.UserSettings.Where(s => s.UserId == userId).Select(s => s.PaydayDay).FirstOrDefaultAsync(ct);
        return new CashflowContext(today, liquid, accounts, cards, recurring, installments, payday,
            Math.Abs(spentAccount) + Math.Abs(spentCard));
    }

    /// <summary>[from, to] aralığındaki çıkışlar (negatif tutarlı).</summary>
    public static IEnumerable<CashEvent> Outflows(CashflowContext c, DateOnly from, DateOnly to)
    {
        foreach (var card in c.Cards)
        {
            if (card.Statement is { PeriodDebt: > 0 } s && s.Currency == FinanceMath.BaseCurrency && s.DueDate >= from && s.DueDate <= to)
                yield return new CashEvent(s.DueDate, -s.PeriodDebt, ObligationTypes.CardPayment, $"{card.DisplayName} son ödeme");
        }

        foreach (var p in c.Installments)
        {
            var s = p.Card.Statement!;
            var pay = CashflowMath.InstallmentPayDate(p.Installment.DueMonth, s.StatementDate.Day, s.DueDate.Day);
            if (pay >= from && pay <= to)
                yield return new CashEvent(pay, -p.Installment.Amount, ObligationTypes.Installment, p.Title);
        }

        foreach (var r in c.Recurring.Where(r => !RecurringKeys.IsCard(r.CounterpartyKey) && !RecurringKeys.IsIncome(r.CounterpartyKey)))
        {
            if (r.NextExpectedDate is not { } next)
                continue;
            foreach (var d in CashflowMath.Occurrences(next, r.PeriodDays, r.DayOfMonth, from, to))
                yield return new CashEvent(d, -r.ExpectedAmount, ObligationTypes.FromRecurring(r.Type), r.Name);
        }
    }

    /// <summary>[from, to] aralığındaki beklenen gelirler (hesaba düzenli giren paralar).</summary>
    public static IEnumerable<CashEvent> Inflows(CashflowContext c, DateOnly from, DateOnly to)
    {
        foreach (var r in c.Recurring.Where(r => !RecurringKeys.IsCard(r.CounterpartyKey) && RecurringKeys.IsIncome(r.CounterpartyKey)))
        {
            if (r.NextExpectedDate is not { } next)
                continue;
            foreach (var d in CashflowMath.Occurrences(next, r.PeriodDays, r.DayOfMonth, from, to))
                yield return new CashEvent(d, r.ExpectedAmount, "income", r.Name);
        }
    }

    /// <summary>
    /// Bir sonraki maaş günü: kullanıcı ayarı → tespit edilen maaş (05) → yoksa ay sonu.
    /// Maaş gününde para geldiği için o gün harcama penceresine dahil değil.
    /// </summary>
    public static PaydayWindow Payday(CashflowContext c)
    {
        var today = c.Today;
        DateOnly? payday = c.PaydayDay is { } day ? CashflowMath.NextPayday(day, today) : null;
        if (payday is null)
        {
            var salary = c.Recurring.Where(r => r.Type == RecurringTypes.Salary && r.NextExpectedDate is not null)
                .OrderByDescending(r => r.ExpectedAmount).FirstOrDefault();
            if (salary is not null)
                payday = CashflowMath.Occurrences(salary.NextExpectedDate!.Value, salary.PeriodDays, salary.DayOfMonth,
                    today.AddDays(1), today.AddDays(62)).Cast<DateOnly?>().FirstOrDefault();
        }

        if (payday is { } p)
            return new PaydayWindow(p, true, Math.Max(1, FinanceMath.DaysBetween(today, p)), p.AddDays(-1));
        var monthEnd = LocalCalendar.LastOfMonth(today);
        return new PaydayWindow(monthEnd, false, FinanceMath.DaysBetween(today, monthEnd) + 1, monthEnd);
    }
}

public static class ObligationTypes
{
    public const string CardPayment = "card_payment";
    public const string Installment = "installment";
    public const string Subscription = "subscription";
    public const string Rent = "rent";
    public const string Bill = "bill";
    public const string Loan = "loan";
    public const string Other = "other";

    public static string FromRecurring(string type) => type switch
    {
        RecurringTypes.Subscription => Subscription,
        RecurringTypes.Rent => Rent,
        RecurringTypes.Bill or RecurringTypes.Dues => Bill,
        RecurringTypes.Loan => Loan,
        _ => Other,
    };
}
