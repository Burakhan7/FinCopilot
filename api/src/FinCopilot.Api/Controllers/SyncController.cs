using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Sync;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

[ApiController]
[Authorize]
[Route("sync")]
public sealed class SyncController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Kullanıcı yenilemesi (uygulama açılışı / aşağı çekme): bağlı bankalar son başarılı senkrondan bugüne,
    /// kullanıcı tetikli olarak arka planda güncellenir. İlerleme: GET /consents/{id} → lastSync (kind: user_refresh).
    /// </summary>
    [HttpPost]
    [ProducesResponseType<RefreshRequestDto>(StatusCodes.Status202Accepted)]
    public async Task<ActionResult<RefreshRequestDto>> Refresh(CancellationToken ct) =>
        Accepted(await mediator.Send(new RequestRefreshCommand(User.GetUserId()), ct));
}
