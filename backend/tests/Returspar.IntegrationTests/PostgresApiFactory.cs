using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Returspar.IntegrationTests;

// Startar en riktig Postgres i en container och pekar API:t mot den.
// Samma databas som i drift, så att testerna inte blir gröna här och röda på Render.
public class PostgresApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string FrontendOrigin = "http://localhost:8081";

    // Lösenordet som seedern ger alla testkonton. Bara för testerna, aldrig samma som i drift.
    public const string SeedPassword = "testkonto-losenord-123";

    // API:ts klocka. Testerna kan flytta den framåt med Clock.Advance i stället för att vänta. Börjar på en hel
    // sekund: Postgres sparar mikrosekunder, så en tid med finare upplösning kommer inte tillbaka likadan.
    public FakeTimeProvider Clock { get; } =
        new(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public Task InitializeAsync() => _db.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
        builder.UseSetting("Frontend:Origin", FrontendOrigin);
        builder.UseSetting("Seed:Password", SeedPassword);
        // En ny slumpad nyckel för varje testkörning, så att ingen nyckel behöver ligga i repot.
        builder.UseSetting("Jwt:Key", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48)));
        // Testerna loggar in många gånger från samma adress. Taket själv testas i RateLimitTests (MB-6).
        builder.UseSetting("RateLimit:PermitLimit", "1000");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public new Task DisposeAsync() => _db.DisposeAsync().AsTask();
}
