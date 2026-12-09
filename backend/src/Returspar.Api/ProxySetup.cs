using Microsoft.AspNetCore.HttpOverrides;

namespace Returspar.Api;

// På Render går alla anrop genom Renders proxy. Utan det här ser API:t proxyns adress, och alla
// användare delar då på samma tak för inloggningsförsök (MB-6).
public static class ProxySetup
{
    public static IServiceCollection AddProxySupport(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            // Bara den sista adressen i X-Forwarded-For räknas, den som proxyn själv lade till.
            // Adresser som klienten skickar i huvudet ignoreras.
            options.ForwardLimit = 1;
            // Renders proxyer har inga fasta adresser. Säkert bara för att API:t inte nås förbi proxyn.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    // Påslaget bara bakom en proxy (ForwardedHeaders:Enabled på Render). Utan proxy kan vem som helst
    // skicka ett eget X-Forwarded-For och få en ny adress, och därmed ett nytt tak, för varje försök.
    public static WebApplication UseForwardedHeadersBehindProxy(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            app.UseForwardedHeaders();
        }

        return app;
    }
}
