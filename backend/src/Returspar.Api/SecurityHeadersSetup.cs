namespace Returspar.Api;

// #51 F1 och F3: säkerhetsheaders på alla svar (docs/06, Säkerhet). API:t svarar bara JSON, så inget får
// laddas, ramas in eller skicka vidare adressen, och svaret berättar inte vilken webbserver som kör.
public static class SecurityHeadersSetup
{
    public static WebApplicationBuilder AddSecurityHeaders(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
        return builder;
    }

    public static WebApplication UseSecurityHeaders(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            // När svaret skickas, så att även 429 från taket och fel från undantagshanteraren får dem:
            // undantagshanteraren rensar headers som satts tidigare. Fel som Kestrel själv svarar på,
            // som en för lång rubrik, når aldrig hit.
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                return Task.CompletedTask;
            });
            return next(context);
        });

        return app;
    }
}