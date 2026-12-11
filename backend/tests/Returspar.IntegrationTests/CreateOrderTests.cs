using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// US-1.1 Skicka in returorder (#17) och MB-5 Sätta eget beslut eller företag (#41).
public class CreateOrderTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = "kund@nordverk.example";

    [Fact]
    public async Task Kund_skickar_order_med_tva_lager_och_far_ett_ordernummer()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            customerReference = "IO-55",
            bearings = new[]
            {
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-100" },
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-101" },
            },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var orderNumber = created.GetProperty("orderNumber").GetString();
        Assert.Matches(@"^RO-\d{4,}$", orderNumber);

        var order = await LoadOrderAsync(orderNumber!);
        Assert.Equal("Anna Andersson", order.ContactPerson);
        Assert.Equal(2, order.Bearings.Count);
        Assert.All(order.Bearings, b => Assert.Equal("Registered", b.Status.ToString()));
    }

    [Fact]
    public async Task Ordernumren_ar_unika_och_okar()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);

        var first = await CreateValidOrderAsync(client, typeId, "SN-200");
        var second = await CreateValidOrderAsync(client, typeId, "SN-201");

        Assert.True(int.Parse(second[3..]) > int.Parse(first[3..]));
    }

    [Fact]
    public async Task Order_utan_kontaktperson_visar_felet_vid_faltet_och_sparar_inget()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);
        var before = await CountOrdersAsync();

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "",
            bearings = new[] { new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-300" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.True(errors.TryGetProperty("contactPerson", out _));
        Assert.Equal(before, await CountOrdersAsync());
    }

    [Fact]
    public async Task Lager_utan_typ_storlek_eller_serienummer_visar_felet_pa_raden()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new object[]
            {
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-400" },
                new { size = "", serialNumber = "" },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.True(errors.TryGetProperty("bearings[1].bearingTypeId", out _));
        Assert.True(errors.TryGetProperty("bearings[1].size", out _));
        Assert.True(errors.TryGetProperty("bearings[1].serialNumber", out _));
        Assert.False(errors.TryGetProperty("bearings[0].serialNumber", out _));
    }

    [Fact]
    public async Task Order_utan_lager_visar_lagg_till_minst_ett_lager()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);

        var response = await client.PostAsJsonAsync("/api/orders",
            new { contactPerson = "Anna Andersson", bearings = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.Equal("Lägg till minst ett lager.", errors.GetProperty("bearings")[0].GetString());
    }

    [Fact]
    public async Task Samma_serienummer_tva_ganger_markerar_raden_och_sparar_inget()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);
        var before = await CountOrdersAsync();

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[]
            {
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-500" },
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-501" },
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "sn-500 " },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ErrorsAsync(response);
        Assert.True(errors.TryGetProperty("bearings[2].serialNumber", out _));
        Assert.False(errors.TryGetProperty("bearings[1].serialNumber", out _));
        Assert.Equal(before, await CountOrdersAsync());
    }

    [Fact]
    public async Task Okand_lagertyp_visar_felet_pa_raden()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[] { new { bearingTypeId = 999_999, size = "25x52x15 mm", serialNumber = "SN-600" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ErrorsAsync(response)).TryGetProperty("bearings[0].bearingTypeId", out _));
    }

    [Fact]
    public async Task MB5_ordern_hor_till_mitt_foretag_och_lagren_ar_registrerade_oavsett_anropet()
    {
        // MB-5: en angripare skickar med ett annat företag och en status som får lagren att se klara ut.
        var client = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(client);
        var otherCustomerId = await CustomerIdAsync("Bergsbruket AB");

        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            customerId = otherCustomerId,
            status = "ReturnedToCustomer",
            bearings = new[]
            {
                new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = "SN-700", status = "ReturnedToCustomer" },
            },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var orderNumber = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString();
        var order = await LoadOrderAsync(orderNumber!);
        Assert.Equal(await CustomerIdAsync("Nordverk AB"), order.CustomerId);
        Assert.Equal("Registered", Assert.Single(order.Bearings).Status.ToString());
    }

    [Fact]
    public async Task Tom_rad_i_listan_ger_400_och_inte_serverfel()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);

        var response = await client.PostAsJsonAsync("/api/orders",
            new { contactPerson = "Anna Andersson", bearings = new object?[] { null } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ErrorsAsync(response)).TryGetProperty("bearings[0]", out _));
    }

    [Fact]
    public async Task Utan_inloggning_ger_401()
    {
        // UC-1 4d: sessionen har gått ut.
        var response = await factory.CreateClient().PostAsJsonAsync("/api/orders",
            new { contactPerson = "Anna Andersson", bearings = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("tekniker1@returspar.example")]
    [InlineData("chef@returspar.example")]
    public async Task Bara_kunder_far_skicka_in_ordrar(string email)
    {
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await client.PostAsJsonAsync("/api/orders", new { contactPerson = "X", bearings = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Lagertyperna_finns_for_formularet()
    {
        var client = await factory.CreateLoggedInClientAsync(Customer);

        var response = await client.GetAsync("/api/bearing-types");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var types = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(types.GetArrayLength() >= 5);
        Assert.False(string.IsNullOrEmpty(types[0].GetProperty("name").GetString()));
    }

    private static async Task<int> FirstBearingTypeIdAsync(HttpClient client)
    {
        var types = await client.GetFromJsonAsync<JsonElement>("/api/bearing-types");
        return types[0].GetProperty("id").GetInt32();
    }

    private static async Task<string> CreateValidOrderAsync(HttpClient client, int typeId, string serialNumber)
    {
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[] { new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber } },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;
    }

    private static async Task<JsonElement> ErrorsAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");

    private async Task<Domain.Orders.ReturnOrder> LoadOrderAsync(string orderNumber)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        return await db.ReturnOrders.Include(o => o.Bearings).SingleAsync(o => o.OrderNumber == orderNumber);
    }

    private async Task<int> CountOrdersAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RetursparDbContext>().ReturnOrders.CountAsync();
    }

    private async Task<int> CustomerIdAsync(string name)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        return (await db.Customers.SingleAsync(c => c.Name == name)).Id;
    }
}
