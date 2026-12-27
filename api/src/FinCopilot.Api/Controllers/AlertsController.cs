using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Alerts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

/// <summary>Uyarılar (İP5-7): varsayılan açık olanlar; <c>include=resolved</c> ile çözülmüşler de.</summary>
[ApiController]
[Authorize]
public sealed class AlertsController(ISender mediator) : ControllerBase
{
    [HttpGet("alerts")]
    public Task<IReadOnlyList<AlertDto>> List([FromQuery] bool? unread, [FromQuery] string? include, CancellationToken ct) =>
        mediator.Send(new ListAlertsQuery(User.GetUserId(), unread, string.Equals(include, "resolved", StringComparison.OrdinalIgnoreCase)), ct);

    [HttpPut("alerts/{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) =>
        await mediator.Send(new MarkAlertReadCommand(User.GetUserId(), id), ct) ? NoContent() : NotFound();
}
