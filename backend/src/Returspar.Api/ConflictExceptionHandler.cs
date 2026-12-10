using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Returspar.Domain.Common;

namespace Returspar.Api;

// Ett steg som statusflödet inte tillåter just nu, till exempel en order som redan är mottagen, blir 409.
// Förklaringen hamnar i detail, så att frontenden kan visa den.
public sealed class ConflictExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not InvalidStatusTransitionException conflict)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status409Conflict, Detail = conflict.Message },
            Exception = exception,
        });
    }
}
