using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Domain.Customers;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// US-1.2 Se företagets ordrar (#18). Isoleringen mellan företag är grunden för MB-1 (#37).
public class OrderListTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = "kund@nordverk.example";
    private const string Colleague = "kund2@nordverk.example";
    private const string OtherCompany = "kund@bergsbruk.example";

    [Fact]
    public async Task Foretagets_ordrar_visas_nyast_forst_med_datum_och_antal_lager_per_status()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var first = await CreateOrderAsync(client, "SN-A1", "SN-A2");
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await CreateOrderAsync(client, "SN-B1");
        factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var third = await CreateOrderAsync(client, "SN-C1", "SN-C2", "SN-C3");

        var orders = await GetOrdersAsync(client);

        var numbers = orders.Select(o => o.GetProperty("orderNumber").GetString()).ToList();
        var mine = numbers.Where(n => n == first || n == second || n == third).ToList();
        Assert.Equal([third, second, first], mine);

        var newest = orders.Single(o => o.GetProperty("orderNumber").GetString() == third);
        Assert.Equal(3, newest.GetProperty("bearingCount").GetInt32());
        Assert.Equal(3, newest.GetProperty("statusCounts").GetProperty("Registered").GetInt32());
        Assert.Equal("IO-1", newest.GetProperty("customerReference").GetString());
        Assert.True(newest.GetProperty("createdAt").GetDateTimeOffset() > DateTimeOffset.MinValue);
    }

    [Fact]
    public async Task Kollegans_order_syns_ocksa()
    {
        var colleague = await factory.CreateLoggedInClientAsync(Colleague);
        var orderNumber = await CreateOrderAsync(colleague, "SN-K1");

        var orders = await GetOrdersAsync(await factory.CreateLoggedInClientAsync(Customer));

        Assert.Contains(orders, o => o.GetProperty("orderNumber").GetString() == orderNumber);
    }

    [Fact]
    public async Task Ett_annat_foretags_ordrar_syns_inte()
    {
        var other = await factory.CreateLoggedInClientAsync(OtherCompany);
        var theirs = await CreateOrderAsync(other, "SN-X1");
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var mine = await CreateOrderAsync(client, "SN-M1");

        var orders = await GetOrdersAsync(client);

        var numbers = orders.Select(o => o.GetProperty("orderNumber").GetString()).ToList();
        Assert.Contains(mine, numbers);
        Assert.DoesNotContain(theirs, numbers);
    }

    [Fact]
    public async Task Foretag_utan_ordrar_far_en_tom_lista()
    {
        await CreateCustomerAccountAsync("Tomma Verkstaden AB", "kund@tomma.example");
        var client = await factory.CreateLoggedInClientAsync("kund@tomma.example");

        var orders = await GetOrdersAsync(client);

        Assert.Empty(orders);
    }

    [Theory]
    [InlineData("tekniker1@returspar.example")]
    [InlineData("chef@returspar.example")]
    public async Task Bara_kunder_far_se_orderlistan(string email)
    {
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await client.GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<List<JsonElement>> GetOrdersAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/orders");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
    }

    private static async Task<string> CreateOrderAsync(HttpClient client, params string[] serialNumbers)
    {
        var types = await client.GetFromJsonAsync<JsonElement>("/api/bearing-types");
        var typeId = types[0].GetProperty("id").GetInt32();
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            customerReference = "IO-1",
            bearings = serialNumbers.Select(s => new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = s }),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;
    }

    // Ett eget företag med ett kundkonto, så att testet vet att företaget inte har några ordrar.
    private async Task CreateCustomerAccountAsync(string companyName, string email)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        var company = new Customer { Name = companyName };
        db.Customers.Add(company);
        await db.SaveChangesAsync();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, CustomerId = company.Id };
        Assert.True((await users.CreateAsync(user, PostgresApiFactory.SeedPassword)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, Roles.Customer)).Succeeded);
    }
}
