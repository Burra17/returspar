using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace Returspar.Api.Auth;

// MB-6 Gissa lösenord: tak på antal försök per IP-adress (docs/06).
public static class RateLimitSetup
{
    public const string LoginPolicy = "login";
    public const string RefreshPolicy = "refresh";
    private const string TooManyAttempts = "För många försök. Vänta en minut och försök igen.";

    public static IServiceCollection AddLoginRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimit:PermitLimit", 5);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Login och förnyelse har var sitt tak, så att några omladdningar inte äter upp inloggningsförsöken.
            options.AddPolicy(LoginPolicy, context => PerIpAddress(context, permitLimit));
            options.AddPolicy(RefreshPolicy, context => PerIpAddress(context, permitLimit));
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Detail = TooManyAttempts },
                });
            };
        });

        // På Render går alla anrop genom Renders proxy. Utan det här ser API:t proxyns adress, och alla
        // användare delar då på samma tak. ForwardLimit = 1: bara den sista adressen i X-Forwarded-For
        // räknas, den som proxyn själv lade till. Adresser som klienten skickar i huvudet ignoreras.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            // Renders proxyer har inga fasta adresser. Säkert bara för att API:t inte nås förbi proxyn.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    // Påslaget bara bakom en proxy (ForwardedHeaders:Enabled på Render). Utan proxy kan vem som helst
    // skicka ett eget X-Forwarded-For och få en ny adress, och därmed ett nytt tak, för varje försök.
    public static IApplicationBuilder UseForwardedHeadersBehindProxy(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            app.UseForwardedHeaders();
        }

        return app;
    }

    private static RateLimitPartition<string> PerIpAddress(HttpContext context, int permitLimit) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "okand",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
}
