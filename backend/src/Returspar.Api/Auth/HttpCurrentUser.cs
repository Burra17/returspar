using System.Security.Claims;
using Returspar.Application.Auth;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Auth;

// Läser rollen och företaget ur token i det pågående anropet. Nekar som standard: bara personal ser alla
// företag, och bara en kund med ett företag i sin token ser sitt. Alla andra ser ingenting.
public sealed class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    // Inget anrop alls, till exempel seedern vid start: appen själv, som ser allt.
    public bool SeesAllCustomers =>
        http.HttpContext is not { } context || IsStaff(context.User);

    public int? CustomerId =>
        http.HttpContext?.User is { } user
        && user.IsInRole(Roles.Customer)
        && int.TryParse(user.FindFirst(ClaimNames.CustomerId)?.Value, out var id)
            ? id
            : null;

    private static bool IsStaff(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true
        && (user.IsInRole(Roles.Technician) || user.IsInRole(Roles.CenterManager));
}
