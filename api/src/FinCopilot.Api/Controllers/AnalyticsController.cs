using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Alerts;
using FinCopilot.Application.Analytics;
using FinCopilot.Application.Enrichment;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

/// <summary>Salt-okuma analitik uçlar (LLM eklenirse aynı sorgular tool olur) + simülasyon.</summary>
[ApiController]
[Authorize]
public sealed class AnalyticsController(ISender mediator) : ControllerBase
{
    public sealed record SimulateRequest(decimal Amount, string Frequency, DateOnly StartDate, int? Installments);

    [HttpGet("dashboard/overview")]
    public Task<FinancialOverviewDto> Overview(CancellationToken ct) =>
        mediator.Send(new GetFinancialOverviewQuery(User.GetUserId()), ct);

    [HttpGet("dashboard/safe-to-spend")]
    public Task<SafeToSpendDto> SafeToSpend(CancellationToken ct) =>
        mediator.Send(new GetSafeToSpendQuery(User.GetUserId()), ct);

    [HttpGet("dashboard/obligations")]
    public Task<ObligationsDto> Obligations([FromQuery] int days = 30, CancellationToken ct = default) =>
        mediator.Send(new GetObligationsQuery(User.GetUserId(), days), ct);

    [HttpGet("dashboard/spending")]
    public Task<SpendingBreakdownDto> Spending([FromQuery] string period = "this_month", CancellationToken ct = default) =>
        mediator.Send(new GetSpendingBreakdownQuery(User.GetUserId(), period), ct);

    [HttpGet("dashboard/cashflow")]
    public Task<CashflowForecastDto> Cashflow([FromQuery] int days = 60, CancellationToken ct = default) =>
        mediator.Send(new GetCashflowForecastQuery(User.GetUserId(), days), ct);

    [HttpGet("cards/cycles")]
    public Task<IReadOnlyList<CardCycleDto>> CardCycles(CancellationToken ct) =>
        mediator.Send(new GetCardCyclesQuery(User.GetUserId()), ct);

    [HttpGet("cards/recommendation")]
    public Task<CardRecommendationDto> RecommendCard([FromQuery] decimal amount, CancellationToken ct) =>
        mediator.Send(new RecommendCardQuery(User.GetUserId(), amount), ct);

    [HttpPost("simulations/expense")]
    public Task<SimulationResultDto> Simulate(SimulateRequest r, CancellationToken ct) =>
        mediator.Send(new SimulateExpenseCommand(User.GetUserId(), r.Amount, r.Frequency, r.StartDate, r.Installments), ct);

    [HttpGet("subscriptions")]
    public Task<SubscriptionListDto> Subscriptions(CancellationToken ct) =>
        mediator.Send(new ListSubscriptionsQuery(User.GetUserId()), ct);

    public sealed record SubscriptionStatusRequest(string Status);

    [HttpPut("subscriptions/{id:guid}")]
    public Task<SubscriptionDto> SetSubscriptionStatus(Guid id, SubscriptionStatusRequest r, CancellationToken ct) =>
        mediator.Send(new SetSubscriptionStatusCommand(User.GetUserId(), id, r.Status), ct);

    [HttpGet("alerts")]
    public Task<AlertInboxDto> Alerts(CancellationToken ct) =>
        mediator.Send(new ListAlertsQuery(User.GetUserId()), ct);

    [HttpPost("alerts/{id:guid}/read")]
    public async Task<IActionResult> MarkAlertRead(Guid id, CancellationToken ct)
    {
        await mediator.Send(new MarkAlertReadCommand(User.GetUserId(), id), ct);
        return NoContent();
    }
}
