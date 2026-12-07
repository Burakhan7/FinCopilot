using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.BankData;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

[ApiController]
[Authorize]
public sealed class BankDataController(ISender mediator) : ControllerBase
{
    [HttpGet("accounts")]
    public Task<IReadOnlyList<AccountDto>> Accounts(CancellationToken ct) =>
        mediator.Send(new ListAccountsQuery(User.GetUserId()), ct);

    /// <summary>Ana sayfa özeti: nakit (para birimi bazında), KMH, kart borcu, yaklaşan ödemeler, son işlemler.</summary>
    [HttpGet("overview")]
    public Task<OverviewDto> Overview(CancellationToken ct) =>
        mediator.Send(new GetOverviewQuery(User.GetUserId()), ct);

    [HttpGet("cards")]
    public Task<IReadOnlyList<CardDto>> Cards(CancellationToken ct) =>
        mediator.Send(new ListCardsQuery(User.GetUserId()), ct);

    /// <summary>Kredi kartı döngüleri: sonraki kesim/son ödeme, asgari ödeme, kalan limit, sadece asgari ödenirse faiz.</summary>
    [HttpGet("cards/cycles")]
    public Task<IReadOnlyList<CardCycleDto>> CardCycles(CancellationToken ct) =>
        mediator.Send(new GetCardCyclesQuery(User.GetUserId()), ct);
}
