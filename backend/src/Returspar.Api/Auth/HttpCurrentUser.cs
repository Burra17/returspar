using Returspar.Application.Auth;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Auth;

// Läser rollen och företaget ur token i det pågående anropet.
public sealed class HttpCurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public bool SeesAllCustomers => !(http.HttpContext?.User.IsInRole(Roles.Customer) ?? false);

    public int? CustomerId =>
        http.HttpContext?.User.IsInRole(Roles.Customer) == true
        && int.TryParse(http.HttpContext.User.FindFirst(ClaimNames.CustomerId)?.Value, out var id)
            ? id
            : null;
}
