using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Common;
using FinCopilot.Application.Recurring;
using FinCopilot.Application.Transactions;
using FinCopilot.Domain.Enrichment;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

/// <summary>İP4-6: işlem listesi, kategori düzeltme ve kuralları, harcama dağılımı, düzenli kalemler.</summary>
[ApiController]
[Authorize]
public sealed class TransactionsController(ISender mediator) : ControllerBase
{
    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryNodeDto>> Categories(CancellationToken ct) => mediator.Send(new ListCategoriesQuery(), ct);

    /// <summary>Hesap ve kart hareketleri birleşik, imleçle sayfalı (en yeni önce).</summary>
    [HttpGet("transactions")]
    public Task<TransactionPageDto> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int? category,
        [FromQuery] Guid? accountId, [FromQuery] Guid? cardId, [FromQuery] bool? lowConfidence, [FromQuery] bool? uncategorized,
        [FromQuery] string? q, [FromQuery] string? cursor, CancellationToken ct, [FromQuery] int limit = ListTransactionsQuery.DefaultLimit) =>
        mediator.Send(new ListTransactionsQuery(User.GetUserId(), from, to, category, accountId, cardId, lowConfidence, uncategorized,
            q, cursor, limit), ct);

    /// <summary>Tek hareket (listede görünebilen satır; yoksa 404 transaction_not_found).</summary>
    [HttpGet("transactions/{kind}/{id:guid}")]
    public Task<TransactionDto> Get(string kind, Guid id, CancellationToken ct) =>
        mediator.Send(new GetTransactionQuery(User.GetUserId(), kind, id), ct);

    public sealed record CategoryBody(int CategoryId, bool ApplyToMerchant = false);

    [HttpPut("transactions/{kind}/{id:guid}/category")]
    public Task<CategoryCorrectionResult> Correct(string kind, Guid id, CategoryBody body, CancellationToken ct) =>
        mediator.Send(new CorrectCategoryCommand(User.GetUserId(), kind, id, body.CategoryId, body.ApplyToMerchant), ct);

    [HttpGet("category-rules")]
    public Task<IReadOnlyList<CategoryRuleDto>> Rules(CancellationToken ct) => mediator.Send(new ListCategoryRulesQuery(User.GetUserId()), ct);

    [HttpDelete("category-rules/{id:guid}")]
    public Task<CategoryRuleDeleteResult> DeleteRule(Guid id, CancellationToken ct) =>
        mediator.Send(new DeleteCategoryRuleCommand(User.GetUserId(), id), ct);

    [HttpGet("spending/breakdown")]
    public Task<SpendingBreakdownDto> Breakdown([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct,
        [FromQuery] string groupBy = "category") =>
        mediator.Send(new GetSpendingBreakdownQuery(User.GetUserId(), from, to, groupBy), ct);

    [HttpGet("recurring")]
    public Task<IReadOnlyList<RecurringItemDto>> Recurring([FromQuery] bool includeRejected, [FromQuery] bool includeInactive, CancellationToken ct) =>
        mediator.Send(new ListRecurringQuery(User.GetUserId(), includeRejected, includeInactive), ct);

    public sealed record RecurringBody(string? Action, decimal? ExpectedAmount, string? Name, [property: ValuesFrom(typeof(RecurringTypes))] string? Type);

    [HttpPut("recurring/{id:guid}")]
    public Task<RecurringItemDto> UpdateRecurring(Guid id, RecurringBody body, CancellationToken ct) =>
        mediator.Send(new UpdateRecurringCommand(User.GetUserId(), id, body.Action, body.ExpectedAmount, body.Name, body.Type), ct);

    public sealed record NewRecurringBody(string Name, [property: ValuesFrom(typeof(RecurringTypes))] string Type, decimal Amount, int PeriodDays, DateOnly NextExpectedDate, string? Direction);

    [HttpPost("recurring")]
    [ProducesResponseType<RecurringItemDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RecurringItemDto>> CreateRecurring(NewRecurringBody body, CancellationToken ct)
    {
        var item = await mediator.Send(new CreateRecurringCommand(User.GetUserId(), body.Name, body.Type, body.Amount, body.PeriodDays,
            body.NextExpectedDate, body.Direction), ct);
        return Created($"/recurring/{item.Id}", item);
    }

    [HttpDelete("recurring/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteRecurring(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteRecurringCommand(User.GetUserId(), id), ct);
        return NoContent();
    }
}
