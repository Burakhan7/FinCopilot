using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Common;
using FinCopilot.Application.Forecast;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

/// <summary>Nakit akışı tahmini, günlük harcama limiti ve harcama simülasyonu (İP5-5).</summary>
[ApiController]
[Authorize]
public sealed class ForecastController(ISender mediator) : ControllerBase
{
    /// <summary>Günlük beklenen bakiye (toplam + hesap başına + dağıtılmamış), riskler ve önleyici aktarımlar.</summary>
    [HttpGet("forecast")]
    public Task<ForecastDto> Forecast([FromQuery] int days = 30, CancellationToken ct = default) =>
        mediator.Send(new GetForecastQuery(User.GetUserId(), days), ct);

    /// <summary>Maaş gününe kadar günlük harcama limiti.</summary>
    [HttpGet("safe-to-spend")]
    public Task<SafeToSpendDto> SafeToSpend(CancellationToken ct) => mediator.Send(new GetSafeToSpendQuery(User.GetUserId()), ct);

    public sealed record SimulateExpenseRequest(decimal Amount, [property: ValuesFrom(typeof(SimulationTypes))] string Type, int? Installments, DateOnly? StartDate, Guid? CardId, Guid? AccountId);

    /// <summary>Yeni harcamanın etkisi; hiçbir şey kaydetmez.</summary>
    [HttpPost("simulate/expense")]
    public Task<SimulationDto> Simulate(SimulateExpenseRequest body, CancellationToken ct) =>
        mediator.Send(new SimulateExpenseCommand(User.GetUserId(), body.Amount, body.Type ?? "", body.Installments, body.StartDate, body.CardId,
            body.AccountId), ct);
}
