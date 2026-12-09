using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
    [EnableRateLimiting(RateLimitSetup.LoginPolicy)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var response = await auth.LoginAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: LoginFailed);
        }

        return Ok(response);
    }

    // US-4.2: byter refresh token mot ett nytt par. Anonym, eftersom access token kan ha gått ut.
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitSetup.RefreshPolicy)]
    public async Task<ActionResult<LoginResponse>> Refresh(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        var response = await auth.RefreshAsync(request, cancellationToken);
        if (response is null)
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Logga in igen");
        }

        return Ok(response);
    }

    // US-4.3: återkallar kedjan. Anonym, så att utloggning fungerar även när access token har gått ut.
    // Alltid 204, även för en okänd token, så att ingen kan pröva vilka tokens som finns.
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(request, cancellationToken);
        return NoContent();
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
