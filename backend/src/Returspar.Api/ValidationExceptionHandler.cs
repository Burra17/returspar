using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Returspar.Domain.Common;

namespace Returspar.Api;

// Gör fel i anropet till 400 med ValidationProblemDetails, så att frontenden kan visa varje fel vid sitt fält.
// Nycklarna skrivs som i JSON: Bearings[1].SerialNumber blir bearings[1].serialNumber.
public sealed class ValidationExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var errors = exception switch
        {
            ValidationException validation => validation.Errors
                .GroupBy(e => ToJsonPath(e.PropertyName))
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()),
            // Valideringen ska ha fångat felet innan domänen. Händer det ändå är felet fortfarande kundens.
            DomainRuleException rule => new Dictionary<string, string[]> { [""] = [rule.Message] },
            _ => null,
        };
        if (errors is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ValidationProblemDetails(errors) { Status = StatusCodes.Status400BadRequest },
            Exception = exception,
        });
    }

    // Samma namngivning som JSON-svaren i övrigt. Indexet i Bearings[1] påverkas inte.
    private static string ToJsonPath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
