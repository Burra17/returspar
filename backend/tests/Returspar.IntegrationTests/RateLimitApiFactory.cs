using Microsoft.AspNetCore.Hosting;

namespace Returspar.IntegrationTests;

// API:t som på Render: taket är 5 försök, och IP-adressen kommer från X-Forwarded-For som proxyn
// lägger till. Testerna i RateLimitTests använder var sin adress, så att de inte delar på taket.
public sealed class RateLimitApiFactory : PostgresApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimit:PermitLimit", "5");
        // En timme i stället för en minut, så att sex snabba anrop aldrig hamnar på var sin sida av fönstrets gräns.
        builder.UseSetting("RateLimit:WindowSeconds", "3600");
        builder.UseSetting("ForwardedHeaders:Enabled", "true");
    }
}
