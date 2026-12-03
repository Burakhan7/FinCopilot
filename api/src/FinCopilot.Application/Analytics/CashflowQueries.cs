using FinCopilot.Application.Common;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Options;

namespace FinCopilot.Application.Analytics;

// ---------- #2 get_future_obligations ----------

public sealed record ObligationDto(DateOnly Date, string Type, string Title, decimal Amount);

public sealed record ObligationsDto(string Currency, int Days, decimal Total, IReadOnlyList<ObligationDto> Items);

public sealed record GetObligationsQuery(Guid UserId, int Days = 30) : IRequest<ObligationsDto>;

public sealed class GetObligationsValidator : AbstractValidator<GetObligationsQuery>
{
    public GetObligationsValidator() => RuleFor(x => x.Days).InclusiveBetween(1, 90);
}

public sealed class GetObligationsHandler(CashflowPlanner planner) : IRequestHandler<GetObligationsQuery, ObligationsDto>
{
    public async Task<ObligationsDto> Handle(GetObligationsQuery r, CancellationToken ct)
    {
        var c = await planner.LoadAsync(r.UserId, ct);
        var items = CashflowPlanner.Outflows(c, c.Today, c.Today.AddDays(r.Days - 1))
            .OrderBy(e => e.Date).ThenByDescending(e => -e.Amount)
            .Select(e => new ObligationDto(e.Date, e.Type, e.Title, -e.Amount))
            .ToList();
        return new ObligationsDto(FinanceMath.BaseCurrency, r.Days, items.Sum(i => i.Amount), items);
    }
}

// ---------- #8 get_safe_to_spend ----------

public sealed record SafeToSpendDto(
    DateOnly Date,
    string Currency,
    decimal DailyLimit,
    decimal SpentToday,
    decimal RemainingToday,
    DateOnly Until,
    string UntilReason,
    int DaysLeft,
    string Status,
    DateOnly? ProjectedNegativeDate);

public sealed record GetSafeToSpendQuery(Guid UserId) : IRequest<SafeToSpendDto>;

public sealed class GetSafeToSpendHandler(CashflowPlanner planner, IOptions<AnalyticsOptions> options)
    : IRequestHandler<GetSafeToSpendQuery, SafeToSpendDto>
{
    public async Task<SafeToSpendDto> Handle(GetSafeToSpendQuery r, CancellationToken ct) =>
        SafeToSpend.Compute(await planner.LoadAsync(r.UserId, ct), [], options.Value);
}

public static class SafeToSpend
{
    public const string Ok = "ok";
    public const string Tight = "tight";
    public const string Negative = "negative";

    /// <param name="extra">Simülasyondaki gibi eklenecek varsayımsal çıkışlar.</param>
    public static SafeToSpendDto Compute(CashflowContext c, IReadOnlyList<CashEvent> extra, AnalyticsOptions o)
    {
        var window = CashflowPlanner.Payday(c);
        var committed = -CashflowPlanner.Outflows(c, c.Today, window.LastSpendDay)
            .Concat(extra.Where(e => e.Date >= c.Today && e.Date <= window.LastSpendDay))
            .Sum(e => e.Amount);
        var limit = CashflowMath.DailyLimit(c.Liquid, committed, c.SpentToday, window.DaysLeft);
        var remaining = limit - c.SpentToday;

        var (_, negativeDate) = CashflowMath.Forecast(c.Liquid,
            CashflowPlanner.Outflows(c, c.Today, window.LastSpendDay).Concat(extra), c.Today, window.DaysLeft);
        var status = limit <= 0 || negativeDate is not null ? Negative
            : remaining < limit * o.SafeToSpendTightRatio ? Tight
            : Ok;

        return new SafeToSpendDto(c.Today, FinanceMath.BaseCurrency, limit, c.SpentToday, remaining,
            window.Until, window.IsPayday ? "payday" : "month_end", window.DaysLeft, status,
            status == Negative ? negativeDate ?? c.Today : null);
    }
}

// ---------- #7 forecast_cashflow ----------

public sealed record CashflowForecastDto(
    string Currency, decimal StartBalance, DateOnly? NegativeDate,
    IReadOnlyList<ForecastPoint> Points, IReadOnlyList<CashEvent> Events);

/// <summary>Günlük bakiye projeksiyonu: likit bakiye + beklenen gelirler − bilinen ödemeler.</summary>
public sealed record GetCashflowForecastQuery(Guid UserId, int Days = 60) : IRequest<CashflowForecastDto>;

public sealed class GetCashflowForecastValidator : AbstractValidator<GetCashflowForecastQuery>
{
    public GetCashflowForecastValidator() => RuleFor(x => x.Days).InclusiveBetween(1, 180);
}

public sealed class GetCashflowForecastHandler(CashflowPlanner planner) : IRequestHandler<GetCashflowForecastQuery, CashflowForecastDto>
{
    public async Task<CashflowForecastDto> Handle(GetCashflowForecastQuery r, CancellationToken ct)
    {
        var c = await planner.LoadAsync(r.UserId, ct);
        var to = c.Today.AddDays(r.Days - 1);
        var events = CashflowPlanner.Outflows(c, c.Today, to).Concat(CashflowPlanner.Inflows(c, c.Today, to))
            .OrderBy(e => e.Date).ToList();
        var (points, negative) = CashflowMath.Forecast(c.Liquid, events, c.Today, r.Days);
        return new CashflowForecastDto(FinanceMath.BaseCurrency, c.Liquid, negative, points, events);
    }
}

// ---------- #9 simulate_new_expense ----------

public static class ExpenseFrequency
{
    public const string Once = "once";
    public const string Monthly = "monthly";
    public const string Installment = "installment";
}

public sealed record SimulationResultDto(
    string Currency,
    decimal MonthlyImpact,
    decimal CurrentDailyLimit,
    decimal NewDailyLimit,
    bool GoesNegative,
    DateOnly? NegativeDate,
    IReadOnlyList<string> RiskyMonths);

/// <summary>"Bunu alırsam ne olur?" — 6 aylık projeksiyonla günlük limite ve eksiye düşmeye etkisi.</summary>
public sealed record SimulateExpenseCommand(Guid UserId, decimal Amount, string Frequency, DateOnly StartDate, int? Installments)
    : IRequest<SimulationResultDto>;

public sealed class SimulateExpenseValidator : AbstractValidator<SimulateExpenseCommand>
{
    public SimulateExpenseValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThanOrEqualTo(100_000_000);
        RuleFor(x => x.Frequency).Must(f => f is ExpenseFrequency.Once or ExpenseFrequency.Monthly or ExpenseFrequency.Installment)
            .WithMessage("frequency 'once', 'monthly' veya 'installment' olmalı.");
        RuleFor(x => x.Installments).NotNull().InclusiveBetween(2, 36).When(x => x.Frequency == ExpenseFrequency.Installment);
    }
}

public sealed class SimulateExpenseHandler(CashflowPlanner planner, IOptions<AnalyticsOptions> options)
    : IRequestHandler<SimulateExpenseCommand, SimulationResultDto>
{
    public const int HorizonDays = 180;

    public async Task<SimulationResultDto> Handle(SimulateExpenseCommand r, CancellationToken ct)
    {
        var c = await planner.LoadAsync(r.UserId, ct);
        var start = r.StartDate < c.Today ? c.Today : r.StartDate;
        var extra = Expand(r, start, c.Today.AddDays(HorizonDays - 1)).ToList();

        var current = SafeToSpend.Compute(c, [], options.Value);
        var withExpense = SafeToSpend.Compute(c, extra, options.Value);

        var to = c.Today.AddDays(HorizonDays - 1);
        var events = CashflowPlanner.Outflows(c, c.Today, to).Concat(CashflowPlanner.Inflows(c, c.Today, to)).Concat(extra);
        var (points, negative) = CashflowMath.Forecast(c.Liquid, events, c.Today, HorizonDays);
        var risky = points.Where(p => p.Balance < 0).Select(p => $"{p.Date:yyyy-MM}").Distinct().ToList();

        var monthly = r.Frequency switch
        {
            ExpenseFrequency.Installment => Math.Round(r.Amount / r.Installments!.Value, 2),
            _ => r.Amount,
        };
        return new SimulationResultDto(FinanceMath.BaseCurrency, monthly, current.DailyLimit, withExpense.DailyLimit,
            negative is not null, negative, risky);
    }

    public static IEnumerable<CashEvent> Expand(SimulateExpenseCommand r, DateOnly start, DateOnly to)
    {
        switch (r.Frequency)
        {
            case ExpenseFrequency.Once:
                yield return new CashEvent(start, -r.Amount, "simulation", "Yeni harcama");
                break;
            case ExpenseFrequency.Monthly:
                foreach (var d in CashflowMath.Occurrences(start, 30, start.Day, start, to))
                    yield return new CashEvent(d, -r.Amount, "simulation", "Yeni aylık harcama");
                break;
            default:
                var n = r.Installments!.Value;
                var each = Math.Round(r.Amount / n, 2);
                var i = 0;
                foreach (var d in CashflowMath.Occurrences(start, 30, start.Day, start, start.AddMonths(n)).Take(n))
                    yield return new CashEvent(d, -(++i < n ? each : r.Amount - each * (n - 1)), "simulation", $"Taksit {i}/{n}");
                break;
        }
    }
}
