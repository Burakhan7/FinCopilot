using FinCopilot.Api.Infrastructure;
using FinCopilot.Application.Transactions;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinCopilot.Api.Controllers;

[ApiController]
[Authorize]
public sealed class TransactionsController(ISender mediator) : ControllerBase
{
    public sealed record SetCategoryRequest(int CategoryId, bool ApplyToMerchant);

    /// <summary>Hesap ve kart hareketleri, en yeni önce. <paramref name="cursor"/> önceki yanıtın nextCursor'ı.</summary>
    [HttpGet("transactions")]
    public Task<TransactionPageDto> List(
        [FromQuery] string? source,
        [FromQuery] Guid? sourceId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? categoryId,
        [FromQuery] string? q,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 50,
        CancellationToken ct = default) =>
        mediator.Send(new ListTransactionsQuery(User.GetUserId(), source, sourceId, from, to, categoryId, q, cursor, limit), ct);

    [HttpPut("transactions/{id:guid}/category")]
    public Task<TransactionDto> SetCategory(Guid id, SetCategoryRequest request, CancellationToken ct) =>
        mediator.Send(new SetTransactionCategoryCommand(User.GetUserId(), id, request.CategoryId, request.ApplyToMerchant), ct);

    [HttpGet("categories")]
    public Task<IReadOnlyList<CategoryDto>> Categories(CancellationToken ct) =>
        mediator.Send(new ListCategoriesQuery(), ct);
}
