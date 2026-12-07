using FinCopilot.Application.Abstractions;
using FinCopilot.Application.Rules;
using FinCopilot.Application.Sync;
using FinCopilot.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Application.BankData;

public sealed record InterestEstimateDto(
    decimal CarriedAmount, decimal MonthlyRate, int Days, decimal Interest, decimal Taxes, decimal Total, string Explanation);

/// <param name="MinPaymentSource"><c>statement</c>: ekstredeki tutar · <c>calculated</c>: BDDK oranıyla hesaplandı.</param>
/// <param name="UpcomingDueDate">Bugün ya da sonraki ilk son ödeme günü.</param>
/// <param name="ParametersApproximate">Bugün için yürürlükte parametre bulunamadı, en eski değerler kullanıldı.</param>
public sealed record CardCycleDto(
    Guid CardId,
    string BankName,
    string CardName,
    string? SonNo,
    DateOnly StatementDate,
    DateOnly DueDate,
    decimal PeriodDebt,
    decimal MinPayment,
    string MinPaymentSource,
    decimal? CreditLimit,
    decimal? UsedLimit,
    decimal? AvailableLimit,
    DateOnly NextStatementDate,
    DateOnly NextDueDate,
    DateOnly UpcomingDueDate,
    int DaysUntilDue,
    InterestEstimateDto InterestIfMinPaid,
    bool ParametersApproximate);

/// <summary>Aktif kredi kartlarının döngüleri (son ekstresi olmayan kart atlanır), en yakın son ödemeden başlayarak.</summary>
public sealed record GetCardCyclesQuery(Guid UserId) : IRequest<IReadOnlyList<CardCycleDto>>;

public sealed class GetCardCyclesHandler(IAppDbContext db, IFinancialParameterProvider parameters, TimeProvider clock)
    : IRequestHandler<GetCardCyclesQuery, IReadOnlyList<CardCycleDto>>
{
    public async Task<IReadOnlyList<CardCycleDto>> Handle(GetCardCyclesQuery request, CancellationToken ct)
    {
        var rows = await (
            from c in db.Cards.AsNoTracking()
            join b in db.Banks on c.HhsKod equals b.HhsKod
            where c.UserId == request.UserId && c.IsActive && c.KartTipi == "K"
            let s = db.CardStatements.Where(x => x.CardId == c.Id).OrderByDescending(x => x.StatementDate).FirstOrDefault()
            where s != null
            select new
            {
                c.Id, BankName = b.Name, c.UrunAdi, c.SonNo,
                s!.StatementDate, s.DueDate, s.PeriodDebt, s.MinPayment, s.CreditLimit, s.UsedLimit,
            })
            .ToListAsync(ct);
        if (rows.Count == 0) return [];

        var today = DateOnly.FromDateTime(TurkeyTime.StartOfDay(clock.GetUtcNow()).DateTime);
        var p = await parameters.GetForUserAsync(request.UserId, today, ct);

        return rows
            .Select(r =>
            {
                var c = CardCycleCalculator.Calculate(
                    new StatementInfo(r.StatementDate, r.DueDate, r.PeriodDebt, r.MinPayment, r.CreditLimit, r.UsedLimit), p, today);
                var i = c.InterestIfMinPaid;
                return new CardCycleDto(
                    r.Id, r.BankName, r.UrunAdi ?? "Kredi kartı", r.SonNo,
                    r.StatementDate, r.DueDate, r.PeriodDebt, c.MinPayment, c.MinPaymentSource,
                    r.CreditLimit, r.UsedLimit, c.AvailableLimit,
                    c.NextStatementDate, c.NextDueDate, c.UpcomingDueDate, c.DaysUntilDue,
                    new InterestEstimateDto(i.CarriedAmount, i.MonthlyRate, i.Days, i.Interest, i.Taxes, i.Total, i.Explanation),
                    p.IsApproximate);
            })
            .OrderBy(c => c.UpcomingDueDate).ThenBy(c => c.BankName)
            .ToList();
    }
}
