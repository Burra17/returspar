using Microsoft.AspNetCore.Hosting;

namespace Returspar.IntegrationTests;

// API:t med demodatan påslagen, som i compose och på Render (#49). Övriga tester startar utan den.
public sealed class DemoDataApiFactory : PostgresApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Seed:DemoData", "true");
    }
}