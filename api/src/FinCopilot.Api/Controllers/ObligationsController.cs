using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Obligations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

/// <summary>Taksit takvimi ve gelecek yükümlülükler (İP5-6).</summary>
[ApiController]
[Authorize]
public sealed class ObligationsController(ISender mediator) : ControllerBase
{
    /// <summary>Ay bazında taksitler (08 dönem toplamı esas, alışveriş kırılımı türetilen).</summary>
    [HttpGet("installments/schedule")]
    public Task<InstallmentScheduleDto> Schedule([FromQuery] int months = 12, CancellationToken ct = default) =>
        mediator.Send(new GetInstallmentScheduleQuery(User.GetUserId(), months), ct);

    /// <summary>Kart son ödemeleri ve düzenli giderler, tarih sıralı, karşılama durumuyla.</summary>
    [HttpGet("obligations")]
    public Task<ObligationsDto> Obligations([FromQuery] int days = 30, [FromQuery] bool includeEstimates = false, CancellationToken ct = default) =>
        mediator.Send(new GetObligationsQuery(User.GetUserId(), days, includeEstimates), ct);
}
