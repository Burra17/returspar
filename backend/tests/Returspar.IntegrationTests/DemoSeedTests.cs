using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Domain.Bearings;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// API:t med demodatan påslagen, som i compose och på Render. Övriga tester startar utan den.
public sealed class DemoDataApiFactory : PostgresApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Seed:DemoData", "true");
    }
}

// #49 Testdata: ordrar med lager i olika statusar, så att översikten och tidslinjen har något att visa.
public class DemoSeedTests(DemoDataApiFactory factory) : IClassFixture<DemoDataApiFactory>
{
    [Fact]
    public async Task Demodatan_har_lager_i_alla_statusar_och_ett_som_inte_stod_pa_ordern()
    {
        _ = factory.CreateClient();
        await using var db = DirectDb.Context(factory);

        var bearings = await DemoBearings(db).ToListAsync();

        Assert.Equal(Enum.GetValues<BearingStatus>().Order(), bearings.Select(b => b.Status).Distinct().Order());
        Assert.Contains(bearings, b => b.Unannounced);
        Assert.Contains(bearings, b => b.Status == BearingStatus.InProgress && b.OwnerId != null);
    }

    [Fact]
    public async Task Bada_kundforetagen_har_demoordrar()
    {
        _ = factory.CreateClient();
        await using var db = DirectDb.Context(factory);

        var customers = await db.ReturnOrders
            .Where(o => o.CustomerReference!.StartsWith(DemoSeed.ReferencePrefix))
            .Select(o => o.CustomerId).Distinct().CountAsync();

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
        _ = factory.CreateClient();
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
        _ = factory.CreateClient();
        var before = await DemoOrderCountAsync();

        await factory.Services.SeedDemoDataAsync(factory.Services.GetRequiredService<IConfiguration>());

        Assert.Equal(before, await DemoOrderCountAsync());
        Assert.True(before > 0);
    }

    private static IQueryable<Bearing> DemoBearings(RetursparDbContext db) =>
        db.ReturnOrders
            .Where(o => o.CustomerReference!.StartsWith(DemoSeed.ReferencePrefix))
            .SelectMany(o => o.Bearings);

    private async Task<int> DemoOrderCountAsync()
    {
        await using var db = DirectDb.Context(factory);
        return await db.ReturnOrders.CountAsync(o => o.CustomerReference!.StartsWith(DemoSeed.ReferencePrefix));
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