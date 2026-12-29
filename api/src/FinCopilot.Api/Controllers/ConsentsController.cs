using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Banks;
using FinCopilot.Application.Consents;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

[ApiController]
[Authorize]
[Route("banks")]
public sealed class BanksController(ISender mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<BankDto>> List(CancellationToken ct) => mediator.Send(new ListBanksQuery(), ct);
}

[ApiController]
[Authorize]
[Route("consents")]
public sealed class ConsentsController(ISender mediator) : ControllerBase
{
    /// <param name="GkdYontem">Y: banka sayfasına yönlendirme (varsayılan), A: bankanın kendi uygulamasından onay.</param>
    /// <param name="RedirectUri">Web istemcisi kendi adresini verir (izin listesinde olmalı); mobil boş bırakır.</param>
    /// <param name="Renew">İzin yenileme (D23): banka bağlıyken yeni izin istenir; onaya kadar eski izin çalışır. Yoksa bağlı bankada
    /// <c>consent_already_active</c>.</param>
    public sealed record CreateConsentRequest(string HhsKod, string? GkdYontem, string? RedirectUri, bool? Renew = null);

    /// <summary>Bankanın deep link ile döndürdüğü parametreler (yetKod sadece onayda gelir).</summary>
    public sealed record GkdCallbackRequest(string RizaNo, string DrmKod, string? YetKod);

    [HttpGet]
    public Task<IReadOnlyList<ConsentDto>> List(CancellationToken ct) =>
        mediator.Send(new ListConsentsQuery(User.GetUserId()), ct);

    [HttpGet("{id:guid}")]
    public Task<ConsentDto> Get(Guid id, CancellationToken ct) =>
        mediator.Send(new GetConsentQuery(User.GetUserId(), id), ct);

    [HttpPost]
    [ProducesResponseType<CreateConsentResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreateConsentResult>> Create(CreateConsentRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CreateConsentCommand(User.GetUserId(), request.HhsKod, request.GkdYontem ?? "Y", request.RedirectUri, request.Renew == true), ct);
        return CreatedAtAction(nameof(Get), new { id = result.ConsentId }, result);
    }

    [HttpPost("{id:guid}/callback")]
    public Task<ConsentDto> Callback(Guid id, GkdCallbackRequest request, CancellationToken ct) =>
        mediator.Send(new CompleteGkdCommand(User.GetUserId(), id, request.RizaNo, request.DrmKod, request.YetKod), ct);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        await mediator.Send(new RevokeConsentCommand(User.GetUserId(), id), ct);
        return NoContent();
    }
}
