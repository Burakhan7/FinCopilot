using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.BankData;
using FinCopilot.Application.Cards;
using FinCopilot.Application.Kmh;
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

    /// <summary>KMH kullanımı, tahmini faiz (bankanın tahakkukuyla yan yana) ve kurtarma önerisi (İP5-4).</summary>
    [HttpGet("kmh")]
    public Task<KmhOverviewDto> Kmh(CancellationToken ct) => mediator.Send(new GetKmhQuery(User.GetUserId()), ct);

    public sealed record RecommendCardRequest(decimal Amount, DateOnly? Date, int? Installments);

    /// <summary>Harcama için en uzun faizsiz süreyi veren kredi kartı (İP5-3); taksitlide tutar toplamdır.</summary>
    [HttpPost("cards/recommend")]
    public Task<CardRecommendationDto> Recommend(RecommendCardRequest body, CancellationToken ct) =>
        mediator.Send(new RecommendCardQuery(User.GetUserId(), body.Amount, body.Date, body.Installments), ct);

    /// <summary>Kartın son ödemesi için kaynak hesap planı (İP5-3).</summary>
    [HttpGet("cards/{id:guid}/payment-plan")]
    public async Task<ActionResult<PaymentPlanDto>> PaymentPlan(Guid id, CancellationToken ct) =>
        await mediator.Send(new GetCardPaymentPlanQuery(User.GetUserId(), id), ct) is { } plan ? plan : NotFound();
}
