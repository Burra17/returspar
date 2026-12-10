using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Domain.Bearings;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// US-2.1 Ta emot en order (#24).
public class ReceiveOrderTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = "kund@nordverk.example";
    private const string Technician = "tekniker1@returspar.example";

    [Fact]
    public async Task Tekniker_hittar_ordern_pa_ordernumret()
    {
        var orderNumber = await CreateOrderAsync("SN-1", "SN-2", "SN-3");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.GetAsync($"/api/orders/by-number/{orderNumber}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(orderNumber, order.GetProperty("orderNumber").GetString());
        Assert.Equal("Nordverk AB", order.GetProperty("customerName").GetString());
        Assert.Equal("Anna Andersson", order.GetProperty("contactPerson").GetString());
        Assert.Equal(JsonValueKind.Null, order.GetProperty("receivedAt").ValueKind);
        var bearings = order.GetProperty("bearings").EnumerateArray().ToList();
        Assert.Equal(3, bearings.Count);
        Assert.All(bearings, b => Assert.Equal("Registered", b.GetProperty("status").GetString()));
        Assert.False(string.IsNullOrEmpty(bearings[0].GetProperty("bearingTypeName").GetString()));
    }

    [Fact]
    public async Task Okant_ordernummer_ger_404_med_ingen_order_med_det_numret()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.GetAsync("/api/orders/by-number/RO-999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ingen order med det numret", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Alla_tre_avbockade_far_status_mottagen_med_tidpunkt()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-10", "SN-11", "SN-12");

        var response = await ReceiveAsync(tech, order, BearingIds(order));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await LoadOrderAsync(order);
        Assert.Equal(factory.Clock.GetUtcNow(), saved.ReceivedAt);
        Assert.All(saved.Bearings, b =>
        {
            Assert.Equal(BearingStatus.Received, b.Status);
            Assert.Equal(factory.Clock.GetUtcNow(), b.ReceivedAt);
            // Registrerad av kunden och sedan mottagen av teknikern.
            Assert.Equal([BearingStatus.Registered, BearingStatus.Received],
                b.StatusChanges.OrderBy(c => c.Id).Select(c => c.ToStatus));
        });
    }

    [Fact]
    public async Task Historiken_sparar_fran_vilken_status_lagret_kom()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-15", "SN-16");

        await ReceiveAsync(tech, order, [BearingIds(order)[0]]);

        // Tidslinjen (US-1.4) och ledtiden (US-3.1) behöver båda ändarna av varje steg.
        var saved = await LoadOrderAsync(order);
        Assert.All(saved.Bearings, b => Assert.Equal<BearingStatus?>([null, BearingStatus.Registered],
            b.StatusChanges.OrderBy(c => c.Id).Select(c => c.FromStatus)));
    }

    [Fact]
    public async Task Tva_avbockade_ger_att_det_tredje_far_status_saknas()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-20", "SN-21", "SN-22");
        var ids = BearingIds(order);

        var response = await ReceiveAsync(tech, order, [ids[0], ids[1]]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var statuses = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("bearings")
            .EnumerateArray().ToDictionary(b => b.GetProperty("serialNumber").GetString()!, b => b.GetProperty("status").GetString());
        Assert.Equal("Received", statuses["SN-20"]);
        Assert.Equal("Received", statuses["SN-21"]);
        Assert.Equal("Missing", statuses["SN-22"]);
    }

    [Fact]
    public async Task Lager_som_inte_stod_pa_ordern_blir_mottaget_och_kunden_ser_det()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-30");
        var typeId = await FirstBearingTypeIdAsync(tech);

        var response = await ReceiveAsync(tech, order, BearingIds(order),
            [new { bearingTypeId = typeId, size = "50x110x27 mm", serialNumber = "SN-31", comment = "Låg överst i lådan" }]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var extra = (await LoadOrderAsync(order)).Bearings.Single(b => b.SerialNumber == "SN-31");
        Assert.Equal(BearingStatus.Received, extra.Status);
        Assert.Equal("Låg överst i lådan", extra.ReceiptComment);

        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var list = await customer.GetFromJsonAsync<JsonElement>("/api/orders");
        var summary = list.EnumerateArray().Single(o => o.GetProperty("orderNumber").GetString() == OrderNumber(order));
        Assert.Equal(2, summary.GetProperty("bearingCount").GetInt32());
        Assert.Equal(2, summary.GetProperty("statusCounts").GetProperty("Received").GetInt32());
    }

    [Fact]
    public async Task Lager_som_inte_stod_pa_ordern_utan_kommentar_ger_felet_vid_faltet()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-40");
        var typeId = await FirstBearingTypeIdAsync(tech);

        var response = await ReceiveAsync(tech, order, BearingIds(order),
            [new { bearingTypeId = typeId, size = "50x110x27 mm", serialNumber = "SN-41", comment = "" }]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ErrorsAsync(response)).TryGetProperty("extraBearings[0].comment", out _));
        Assert.Null((await LoadOrderAsync(order)).ReceivedAt);
    }

    [Fact]
    public async Task Lager_som_inte_stod_pa_ordern_med_ett_serienummer_som_redan_finns_ger_400()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-45");
        var typeId = await FirstBearingTypeIdAsync(tech);

        var response = await ReceiveAsync(tech, order, BearingIds(order),
            [new { bearingTypeId = typeId, size = "50x110x27 mm", serialNumber = "sn-45", comment = "Dubblett" }]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ErrorsAsync(response)).TryGetProperty("extraBearings[0].serialNumber", out _));
    }

    [Fact]
    public async Task Ett_lager_fran_en_annan_order_ger_400_och_inget_andras()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-50");
        var (_, other) = await OpenAsTechnicianAsync("SN-51");

        var response = await ReceiveAsync(tech, order, [.. BearingIds(order), .. BearingIds(other)]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await ErrorsAsync(response)).TryGetProperty("receivedBearingIds", out _));
        Assert.Null((await LoadOrderAsync(order)).ReceivedAt);
        Assert.Null((await LoadOrderAsync(other)).ReceivedAt);
    }

    [Fact]
    public async Task En_order_som_redan_ar_mottagen_ger_409_och_inget_andras()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-60", "SN-61");
        var ids = BearingIds(order);
        Assert.Equal(HttpStatusCode.OK, (await ReceiveAsync(tech, order, [ids[0]])).StatusCode);
        var receivedAt = (await LoadOrderAsync(order)).ReceivedAt;
        factory.Clock.Advance(TimeSpan.FromMinutes(5));

        var again = await ReceiveAsync(tech, order, ids);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var saved = await LoadOrderAsync(order);
        Assert.Equal(receivedAt, saved.ReceivedAt);
        Assert.Equal(BearingStatus.Missing, saved.Bearings.Single(b => b.SerialNumber == "SN-61").Status);
    }

    [Fact]
    public async Task Tva_samtidiga_mottagningar_ger_en_vinnare_och_en_409()
    {
        var (tech, order) = await OpenAsTechnicianAsync("SN-70", "SN-71");
        var other = await factory.CreateLoggedInClientAsync("tekniker2@returspar.example");
        var ids = BearingIds(order);

        var responses = await Task.WhenAll(ReceiveAsync(tech, order, [ids[0]]), ReceiveAsync(other, order, ids));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        // Bara vinnarens mottagning finns i historiken: en rad per lager efter registreringen.
        Assert.All((await LoadOrderAsync(order)).Bearings, b => Assert.Equal(2, b.StatusChanges.Count));
    }

    [Theory]
    [InlineData(Customer)]
    [InlineData("chef@returspar.example")]
    public async Task Bara_tekniker_far_ta_emot(string email)
    {
        var (_, order) = await OpenAsTechnicianAsync("SN-80");
        var client = await factory.CreateLoggedInClientAsync(email);

        var lookup = await client.GetAsync($"/api/orders/by-number/{OrderNumber(order)}");
        var receive = await ReceiveAsync(client, order, BearingIds(order));

        Assert.Equal(HttpStatusCode.Forbidden, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, receive.StatusCode);
        Assert.Null((await LoadOrderAsync(order)).ReceivedAt);
    }

    // Kunden skickar en order, och teknikern slår upp den på ordernumret.
    private async Task<(HttpClient Tech, JsonElement Order)> OpenAsTechnicianAsync(params string[] serialNumbers)
    {
        var orderNumber = await CreateOrderAsync(serialNumbers);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        var order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        return (tech, order);
    }

    private async Task<string> CreateOrderAsync(params string[] serialNumbers)
    {
        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var typeId = await FirstBearingTypeIdAsync(customer);
        var response = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = serialNumbers.Select(s => new { bearingTypeId = typeId, size = "25x52x15 mm", serialNumber = s }),
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString()!;
    }

    private static Task<HttpResponseMessage> ReceiveAsync(
        HttpClient client, JsonElement order, int[] receivedBearingIds, object[]? extraBearings = null) =>
        client.PostAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/receive",
            new { receivedBearingIds, extraBearings = extraBearings ?? [] });

    private static int[] BearingIds(JsonElement order) =>
        order.GetProperty("bearings").EnumerateArray().Select(b => b.GetProperty("id").GetInt32()).ToArray();

    private static string OrderNumber(JsonElement order) => order.GetProperty("orderNumber").GetString()!;

    private static async Task<int> FirstBearingTypeIdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/bearing-types"))[0].GetProperty("id").GetInt32();

    private static async Task<JsonElement> ErrorsAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");

    private async Task<ReturnOrder> LoadOrderAsync(JsonElement order)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        return await db.ReturnOrders.AsNoTracking()
            .Include(o => o.Bearings).ThenInclude(b => b.StatusChanges)
            .SingleAsync(o => o.Id == order.GetProperty("id").GetInt32());
    }
}
