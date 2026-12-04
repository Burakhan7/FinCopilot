using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinCopilot.Api.Infrastructure;

/// <summary>
/// Aynı tek kullanımlık değerin (SMS kodu, doğrulama bileti, refresh token) eşzamanlı iki istekte kullanılması:
/// ilki kazanır, ikincisi 409 concurrent_request alır.
/// </summary>
internal sealed class ConcurrencyExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateConcurrencyException)
            return false;

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "İstek aynı anda başka bir istekle çakıştı. Tekrar deneyin.",
                Extensions = { ["code"] = "concurrent_request" },
            },
        });
    }
}
