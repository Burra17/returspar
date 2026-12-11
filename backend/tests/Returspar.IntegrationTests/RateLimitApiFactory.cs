using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Returspar.IntegrationTests;

// API:t som på Render: taket är 5 försök, och användarens adress kommer från CF-Connecting-IP som Cloudflare
// sätter. Testerna i RateLimitTests använder var sin adress, så att de inte delar på taket.
public sealed class RateLimitApiFactory : PostgresApiFactory
{
    // Testservern har ingen riktig anslutning. Rubriken låter ett test välja vilken av Renders interna
    // lastbalanserare anropet kommer från, så som API:t ser det på Render.
    public const string ConnectionIpHeader = "X-Test-Connection-Ip";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimit:PermitLimit", "5");
        // En timme i stället för en minut, så att sex snabba anrop aldrig hamnar på var sin sida av fönstrets gräns.
        builder.UseSetting("RateLimit:WindowSeconds", "3600");
        builder.UseSetting("ForwardedHeaders:Enabled", "true");
        builder.ConfigureTestServices(services => services.AddTransient<IStartupFilter, ConnectionIpFilter>());
    }

    private sealed class ConnectionIpFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[ConnectionIpHeader].ToString(), out var address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                return nextMiddleware(context);
            });
            next(app);
        };
    }
}