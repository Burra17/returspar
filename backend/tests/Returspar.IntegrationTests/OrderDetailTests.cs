using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// US-1.3 Se en order och dess lager (#19), med MB-1 för ett annat företags order och MB-2 för interna fält.
public class OrderDetailTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = TestOrders.Customer;
    private const string OtherCompany = "kund@bergsbruk.example";

    [Fact]
    public async Task En_order_med_fyra_lager_visar_serienummer_status_och_beslut_for_alla()
    {
        var (orderId, _) = await CreateOrderAsync("D1", missing: false, extra: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{orderId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<JsonElement>();
        var bearings = order.GetProperty("bearings").EnumerateArray().ToList();
        Assert.Equal(["D1-1", "D1-2", "D1-3", "D1-4"], bearings.Select(b => b.GetProperty("serialNumber").GetString()));
        Assert.Equal(["Inspected", "Received", "Received", "Received"], bearings.Select(b => b.GetProperty("status").GetString()));
        Assert.Equal(["Scrap", null, null, null], bearings.Select(b => b.GetProperty("outcome").GetString()));
        Assert.All(bearings, b => Assert.Equal("25x52x15 mm", b.GetProperty("size").GetString()));
        Assert.All(bearings, b => Assert.False(string.IsNullOrEmpty(b.GetProperty("bearingTypeName").GetString())));
    }

    [Fact]
    public async Task Ordern_har_nummer_referens_datum_och_antal_per_status()
    {
        var (orderId, orderNumber) = await CreateOrderAsync("D2", missing: true, extra: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var order = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

        Assert.Equal(orderNumber, order.GetProperty("orderNumber").GetString());
        Assert.Equal("PO-D2", order.GetProperty("customerReference").GetString());
        Assert.True(order.TryGetProperty("createdAt", out _));
        var counts = order.GetProperty("statusCounts");
        Assert.Equal(1, counts.GetProperty("Inspected").GetInt32());
        Assert.Equal(2, counts.GetProperty("Received").GetInt32());
        Assert.Equal(1, counts.GetProperty("Missing").GetInt32());
    }

    [Fact]
    public async Task Ett_lager_som_inte_kom_fram_har_status_saknas()
    {
        var (orderId, _) = await CreateOrderAsync("D3", missing: true, extra: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var order = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}");

        var last = order.GetProperty("bearings").EnumerateArray().Last();
        Assert.Equal(("D3-4", "Missing"), (last.GetProperty("serialNumber").GetString(), last.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task Ett_lager_som_inte_stod_pa_ordern_visas_sist_som_inte_anmalt_utan_teknikerns_kommentar()
    {
        var (orderId, _) = await CreateOrderAsync("D4", missing: false, extra: true);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{orderId}");

        var bearings = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bearings").EnumerateArray().ToList();
        Assert.Equal(5, bearings.Count);
        Assert.Equal(("D4-X", true), (bearings[4].GetProperty("serialNumber").GetString(), bearings[4].GetProperty("unannounced").GetBoolean()));
        Assert.All(bearings.Take(4), b => Assert.False(b.GetProperty("unannounced").GetBoolean()));
        Assert.DoesNotContain("Låg överst i lådan", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MB2_svaret_har_inga_interna_falt()
    {
        var (orderId, _) = await CreateOrderAsync("D5", missing: false, extra: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var bearing = (await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{orderId}"))
            .GetProperty("bearings").EnumerateArray().First();

        var fields = bearing.EnumerateObject().Select(p => p.Name).ToList();
        Assert.Equal(["id", "serialNumber", "bearingTypeName", "size", "status", "outcome", "unannounced"], fields);
    }

    [Fact]
    public async Task MB1_ett_annat_foretags_order_ger_404()
    {
        var (orderId, _) = await CreateOrderAsync("D6", missing: false, extra: false);
        var other = await factory.CreateLoggedInClientAsync(OtherCompany);

        var response = await other.GetAsync($"/api/orders/{orderId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("D6-1", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task En_order_som_inte_finns_ger_404()
    {
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync("/api/orders/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(TestOrders.Technician)]
    [InlineData(TestOrders.Manager)]
    public async Task Bara_kunder_far_oppna_ordern_an_sa_lange(string email)
    {
        var (orderId, _) = await CreateOrderAsync("D8-" + email[..4], missing: false, extra: false);
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await client.GetAsync($"/api/orders/{orderId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Location_fran_en_ny_order_leder_till_ordern()
    {
        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[] { new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = "D9-1" } },
        });

        var response = await customer.GetAsync(created.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // En order med fyra lager. Det första är skrotat (beslut Skrota), det fjärde saknas om missing, och ett femte
    // lager som inte stod på ordern läggs till vid mottagningen om extra. Svarar med orderns id och nummer.
    private async Task<(int Id, string Number)> CreateOrderAsync(string prefix, bool missing, bool extra)
    {
        var serials = Enumerable.Range(1, 4).Select(i => $"{prefix}-{i}").ToArray();
        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            customerReference = $"PO-{prefix}",
            bearings = serials.Select(s => new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = s }),
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orderNumber = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;

        var tech = await factory.CreateLoggedInClientAsync(TestOrders.Technician);
        var order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        var orderId = order.GetProperty("id").GetInt32();
        var ids = order.GetProperty("bearings").EnumerateArray()
            .ToDictionary(b => b.GetProperty("serialNumber").GetString()!, b => b.GetProperty("id").GetInt32());
        var received = serials.Take(missing ? 3 : 4).Select(s => ids[s]).ToArray();
        object[] extras = extra
            ? [new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = $"{prefix}-X", comment = "Låg överst i lådan" }]
            : [];
        Assert.Equal(HttpStatusCode.OK, (await tech.PostAsJsonAsync($"/api/orders/{orderId}/receive",
            new { receivedBearingIds = received, extraBearings = extras })).StatusCode);

        var first = ids[serials[0]];
        Assert.Equal(HttpStatusCode.OK, (await tech.PostAsync($"/api/bearings/{first}/start", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await tech.PostAsJsonAsync($"/api/bearings/{first}/decisions",
            new { damageClass = 4, outcome = "Scrap", damageTypes = new[] { "Cracking" } })).StatusCode);
        return (orderId, orderNumber);
    }
}
