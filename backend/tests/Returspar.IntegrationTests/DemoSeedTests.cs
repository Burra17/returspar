using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Api.Auth;
using Returspar.Domain.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;


// #49 Testdata: ordrar med lager i olika statusar, så att översikten och tidslinjen har något att visa.
public class DemoSeedTests(DemoDataApiFactory factory) : IClassFixture<DemoDataApiFactory>
{
    [Fact]
    public async Task Demodatan_har_lager_i_alla_statusar_och_ett_som_inte_stod_pa_ordern()
    {
        StartApi();
        await using var db = DirectDb.Context(factory);

        var bearings = await DemoBearings(db).ToListAsync();

        Assert.Equal(Enum.GetValues<BearingStatus>().Order(), bearings.Select(b => b.Status).Distinct().Order());
        Assert.Contains(bearings, b => b.Unannounced);
        Assert.Contains(bearings, b => b.Status == BearingStatus.InProgress && b.OwnerId != null);
    }

    [Fact]
    public async Task Bada_kundforetagen_har_demoordrar()
    {
        StartApi();
        await using var db = DirectDb.Context(factory);

        var customers = await db.DemoOrders().Select(o => o.CustomerId).Distinct().CountAsync();

        Assert.Equal(2, customers);
    }

    [Fact]
    public async Task Oversikten_har_tva_medianer()
    {
        var manager = await factory.CreateLoggedInClientAsync(TestOrders.Manager);

        var leadTime = (await manager.GetFromJsonAsync<JsonElement>("/api/dashboard")).GetProperty("leadTime");

        Assert.NotEqual(JsonValueKind.Null, leadTime.GetProperty("toDecision").GetProperty("medianDays").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, leadTime.GetProperty("toReturned").GetProperty("medianDays").ValueKind);
    }

    [Fact]
    public async Task Tidslinjen_for_ett_skickat_lager_visar_hela_vagen_for_kunden()
    {
        StartApi();
        int orderId, bearingId;
        await using (var db = DirectDb.Context(factory))
        {
            var bearing = await DemoBearings(db)
                .Where(b => b.Status == BearingStatus.ReturnedToCustomer)
                .OrderBy(b => b.Id).FirstAsync();
            (orderId, bearingId) = (bearing.ReturnOrderId, bearing.Id);
        }

        var owner = await CustomerEmailAsync(orderId);
        var customer = await factory.CreateLoggedInClientAsync(owner);
        var response = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}/bearings/{bearingId}");

        Assert.Equal(
            ["Registered", "Received", "Inspected", "InProgress", "ReturnedToCustomer"],
            response.GetProperty("timeline").EnumerateArray().Select(s => s.GetProperty("status").GetString()));
        Assert.NotEqual(JsonValueKind.Null, response.GetProperty("decision").ValueKind);
    }

    [Fact]
    public async Task En_andra_korning_skapar_inga_fler_ordrar()
    {
        StartApi();
        var before = await DemoOrderCountAsync();

        await factory.Services.SeedDemoDataAsync(factory.Services.GetRequiredService<IConfiguration>());

        Assert.Equal(before, await DemoOrderCountAsync());
        Assert.True(before > 0);
    }

    // Demodatan är en bekvämlighet för den som rättar. Ett fel i den, här en databas som inte svarar, ska
    // loggas och inte stoppa API:t när det startar.
    [Fact]
    public async Task Ett_fel_i_demodatan_stoppar_inte_starten()
    {
        var options = new DbContextOptionsBuilder<RetursparDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=saknas;Username=saknas;Password=saknas;Timeout=2")
            .Options;
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(TimeProvider.System)
            .AddScoped(_ => new RetursparDbContext(options, new HttpCurrentUser(new HttpContextAccessor())))
            .BuildServiceProvider();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Seed:DemoData"] = "true" })
            .Build();

        var exception = await Record.ExceptionAsync(() => services.SeedDemoDataAsync(configuration));

        Assert.Null(exception);
    }

    // Seedern körs när API:t startar, och fabriken startar API:t första gången en klient skapas.
    private void StartApi() => _ = factory.CreateClient();

    private static IQueryable<Bearing> DemoBearings(RetursparDbContext db) =>
        db.DemoOrders().SelectMany(o => o.Bearings);

    private async Task<int> DemoOrderCountAsync()
    {
        await using var db = DirectDb.Context(factory);
        return await db.DemoOrders().CountAsync();
    }

    // Kundens konto för ordern: Nordverk eller Bergsbruket.
    private async Task<string> CustomerEmailAsync(int orderId)
    {
        await using var db = DirectDb.Context(factory);
        var customerId = await db.ReturnOrders.Where(o => o.Id == orderId).Select(o => o.CustomerId).SingleAsync();
        return customerId == await db.Customers.Where(c => c.Name == UserSeed.Nordverk).Select(c => c.Id).SingleAsync()
            ? TestOrders.Customer
            : TestOrders.OtherCompany;
    }
}