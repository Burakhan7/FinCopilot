using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

[ApiController]
[Authorize]
[Route("me")]
public sealed class MeController(ISender mediator) : ControllerBase
{
    /// <param name="Pin">Sadece değiştirirken.</param>
    /// <param name="VerificationToken">Sadece değiştirirken: POST /auth/otp/verify bileti.</param>
    public sealed record SetTcknRequest(string Tckn, string? Pin = null, string? VerificationToken = null);

    [HttpGet]
    public Task<MeDto> Get(CancellationToken ct) => mediator.Send(new GetMeQuery(User.GetUserId()), ct);

    /// <summary>
    /// İlk banka bağlamadan önce çağrılır. Değiştirmek: SMS bileti + PIN, onaylı banka bağlantısı yokken
    /// (bankada kimlik uyuşmazlığı, iptal kodu 08); bekleyen rızalar bankada iptal edilir.
    /// </summary>
    [HttpPut("tckn")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetTckn(SetTcknRequest request, CancellationToken ct)
    {
        await mediator.Send(new SetTcknCommand(User.GetUserId(), request.Tckn, request.Pin, request.VerificationToken), ct);
        return NoContent();
    }
}
