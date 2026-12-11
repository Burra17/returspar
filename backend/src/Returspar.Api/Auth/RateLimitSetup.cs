using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Returspar.Api.Auth;

// MB-6 Gissa lösenord: tak på antal försök per IP-adress (docs/06). Bakom Render kommer adressen från
// CF-Connecting-IP, se ProxySetup.
public static class RateLimitSetup
{
    public const string LoginPolicy = "login";
    public const string RefreshPolicy = "refresh";
    private const string TooManyAttempts = "För många försök. Vänta en minut och försök igen.";

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        // Värdena står i appsettings.json och ändras i testerna.
        var permitLimit = configuration.GetValue<int?>("RateLimit:PermitLimit")
            ?? throw new InvalidOperationException("RateLimit:PermitLimit saknas.");
        var window = TimeSpan.FromSeconds(configuration.GetValue<int?>("RateLimit:WindowSeconds")
            ?? throw new InvalidOperationException("RateLimit:WindowSeconds saknas."));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Login och förnyelse har var sitt tak, så att några omladdningar inte äter upp inloggningsförsöken.
            options.AddPolicy(LoginPolicy, context => PerIpAddress(context, permitLimit, window));
            options.AddPolicy(RefreshPolicy, context => PerIpAddress(context, permitLimit, window));
            options.OnRejected = async (context, cancellationToken) =>
            {
                // Hela fönstrets längd, inte exakt tid kvar: en övre gräns som alltid räcker.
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

        return services;
    }

    private static RateLimitPartition<string> PerIpAddress(HttpContext context, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(context.Connection.RemoteIpAddress),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 });

    // En användare med IPv6 har normalt ett helt /64-nät och kan byta adress inom det, så taket räknas per nät.
    private static string PartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return "utan-adress";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }
}
