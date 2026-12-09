using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Returspar.Application.Auth;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Auth;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    // US-4.1: samma svar för okänd e-post och fel lösenord.
    private const string LoginFailed = "Fel e-post eller lösenord";

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var response = await auth.LoginAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: LoginFailed);
        }

        return Ok(response);
    }

    // Vem token tillhör. Id kommer från den verifierade token (sub), aldrig från requesten.
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimNames.UserId)?.Value;
        var user = userId is null ? null : await auth.GetCurrentUserAsync(userId, cancellationToken);

        // Token är giltig men användaren finns inte längre, till exempel borttagen.
        return user is null ? Unauthorized() : Ok(user);
    }
}
