using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Returspar.Domain.Common;

namespace Returspar.Api;

// Domänfel som inte är fel i anropet, utan i läget:
// - lagret ägs av en annan tekniker (NotOwnerException) blir 403
// - ett steg som statusflödet inte tillåter just nu, till exempel en order som redan är mottagen, blir 409
// Förklaringen hamnar i detail, så att frontenden kan visa den.
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? status = exception switch
        {
            NotOwnerException => StatusCodes.Status403Forbidden,
            InvalidStatusTransitionException => StatusCodes.Status409Conflict,
            _ => null,
        };
        if (status is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = status, Detail = exception.Message },
            Exception = exception,
        });
    }
}
