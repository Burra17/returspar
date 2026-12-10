using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Returspar.Application.Auth;
using Returspar.Infrastructure.Auth;

namespace Returspar.Api.Auth;

public static class AuthenticationSetup
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        // Vem som gör anropet, för filtret som håller företagen isär (US-1.2, MB-1).
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        // TokenIssuer signerar vid inloggning. JwtBearer kontrollerar signatur och livslängd vid varje anrop.
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((options, jwtOptions, time) =>
            {
                var jwt = jwtOptions.Value;
                options.MapInboundClaims = false; // behåll namnen sub, role och customer_id
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.SigningKey,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    // Livslängden kontrolleras mot appens klocka, samma som TokenIssuer använder.
                    LifetimeValidator = (notBefore, expires, _, parameters) =>
                    {
                        var now = time.GetUtcNow().UtcDateTime;
                        return expires is not null
                            && now < expires.Value + parameters.ClockSkew
                            && (notBefore is null || now + parameters.ClockSkew >= notBefore.Value);
                    },
                    NameClaimType = ClaimNames.UserId,
                    RoleClaimType = ClaimNames.Role,
                };
            });

        // Allt kräver inloggning om inget annat sägs. En ny endpoint som någon glömmer att skydda
        // blir stängd från början: glömska ska göra den stängd, aldrig öppen.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }
}
