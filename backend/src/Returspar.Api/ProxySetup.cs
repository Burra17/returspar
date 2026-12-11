using System.Net;

namespace Returspar.Api;

// På Render går alla anrop genom Cloudflare och sedan en av Renders interna lastbalanserare. API:t ser bara
// lastbalanserarens adress, så taket för inloggningsförsök (MB-6) räknades per lastbalanserare i stället för
// per användare (#51, F4).
public static class ProxySetup
{
    // Cloudflare sätter rubriken till användarens adress och skriver över ett värde som klienten själv skickar.
    // X-Forwarded-For går inte att lita på, eftersom Render inte rensar den, och True-Client-IP sätts bara på
    // vissa planer. Förutsätter att API:t bara nås genom Cloudflare, vilket gäller för onrender.com.
    public const string ClientIpHeader = "CF-Connecting-IP";

    // Påslaget bara bakom Cloudflare (ForwardedHeaders:Enabled på Render). Utan proxy kan vem som helst
    // skicka en egen rubrik och få en ny adress, och därmed ett nytt tak, för varje försök.
    public static WebApplication UseClientIpBehindProxy(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            return app;
        }

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ProxySetup));
        app.Use((context, next) =>
        {
            if (IPAddress.TryParse(context.Request.Headers[ClientIpHeader].ToString(), out var clientIp))
            {
                context.Connection.RemoteIpAddress = clientIp;
            }
            else
            {
                // Lastbalanserarens adress byts mellan anropen och får inte användas. Utan adress delar alla
                // sådana anrop ett tak, så taket stängs hellre för mycket än för lite.
                logger.LogWarning("{Header} saknas eller är ogiltig, anropet räknas utan adress.", ClientIpHeader);
                context.Connection.RemoteIpAddress = null;
            }

            return next(context);
        });

        return app;
    }
}