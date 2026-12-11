using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Bearings;

namespace Returspar.IntegrationTests;

// Mätvärde 2 Statusfrågor som kunden löser själv (#50). Varje test flyttar först klockan 60 dagar framåt, så att
// ordrarna från de andra testerna i klassen ligger utanför de senaste 30 dagarna.
public class FollowedInAppTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task En_order_foljs_nar_kunden_oppnat_den_eller_ett_av_dess_lager()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var openedOrder = await ReceivedOrderAsync("F1-1");
        var openedBearing = await ReceivedOrderAsync("F1-2");
        await ReceivedOrderAsync("F1-3");
        await ReceivedOrderAsync("F1-4");

        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync($"/api/orders/{openedOrder.OrderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await customer.GetAsync($"/api/orders/{openedBearing.OrderId}/bearings/{openedBearing.BearingId}")).StatusCode);

        var followed = await FollowedInAppAsync();
        Assert.Equal(50, followed.GetProperty("percent").GetDouble());
        Assert.Equal(2, followed.GetProperty("followed").GetInt32());
        Assert.Equal(4, followed.GetProperty("orders").GetInt32());
        Assert.Equal(30, followed.GetProperty("periodDays").GetInt32());
    }

    [Fact]
    public async Task Att_oppna_samma_order_flera_ganger_raknas_som_en()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var opened = await ReceivedOrderAsync("F2-1");
        await ReceivedOrderAsync("F2-2");
        await ReceivedOrderAsync("F2-3");

        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        await customer.GetAsync($"/api/orders/{opened.OrderId}");
        await customer.GetAsync($"/api/orders/{opened.OrderId}");
        await customer.GetAsync($"/api/orders/{opened.OrderId}/bearings/{opened.BearingId}");

        Assert.Equal(1, (await FollowedInAppAsync()).GetProperty("followed").GetInt32());
    }

    // En order som bara är Registrerad har kunden just skickat in. Det finns inget att fråga om än.
    [Fact]
    public async Task En_order_som_inte_tagits_emot_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        await ReceivedOrderAsync("F3-1");
        await ReceivedOrderAsync("F3-2");
        await ReceivedOrderAsync("F3-3");

        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[] { new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = "F3-4" } },
        });
        var registeredId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync($"/api/orders/{registeredId}")).StatusCode);

        var followed = await FollowedInAppAsync();
        Assert.Equal(0, followed.GetProperty("followed").GetInt32());
        Assert.Equal(3, followed.GetProperty("orders").GetInt32());
    }

    // Kunden hade inget att fråga om innan paketet kom fram, så en öppning före mottagandet räknas inte.
    [Fact]
    public async Task En_oppning_innan_ordern_togs_emot_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        await ReceivedOrderAsync("F6-1");
        await ReceivedOrderAsync("F6-2");
        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = new[] { new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = "F6-3" } },
        });
        var order = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync($"/api/orders/{order.GetProperty("id").GetInt32()}")).StatusCode);

        factory.Clock.Advance(TimeSpan.FromHours(1));
        await ReceiveAsync(order.GetProperty("orderNumber").GetString()!);

        var followed = await FollowedInAppAsync();
        Assert.Equal(0, followed.GetProperty("followed").GetInt32());
        Assert.Equal(3, followed.GetProperty("orders").GetInt32());
    }

    // MB-1: ett annat företags order och ett lager i fel order ger 404, och ingen öppning sparas.
    [Fact]
    public async Task MB1_en_order_som_kunden_inte_nar_ger_ingen_oppning()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var first = await ReceivedOrderAsync("F7-1");
        var second = await ReceivedOrderAsync("F7-2");

        var otherCompany = await factory.CreateLoggedInClientAsync(TestOrders.OtherCompany);
        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        Assert.Equal(HttpStatusCode.NotFound, (await otherCompany.GetAsync($"/api/orders/{first.OrderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherCompany.GetAsync($"/api/orders/{first.OrderId}/bearings/{first.BearingId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await customer.GetAsync($"/api/orders/{first.OrderId}/bearings/{second.BearingId}")).StatusCode);

        await using var db = DirectDb.Context(factory);
        Assert.False(await db.OrderViews.AnyAsync(v => v.ReturnOrderId == first.OrderId || v.ReturnOrderId == second.OrderId));
    }

    [Fact]
    public async Task Farre_an_tre_ordrar_ger_for_lite_data()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var opened = await ReceivedOrderAsync("F4-1");
        await ReceivedOrderAsync("F4-2");

        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        await customer.GetAsync($"/api/orders/{opened.OrderId}");

        var followed = await FollowedInAppAsync();
        Assert.Equal(JsonValueKind.Null, followed.GetProperty("percent").ValueKind);
        Assert.Equal(1, followed.GetProperty("followed").GetInt32());
        Assert.Equal(2, followed.GetProperty("orders").GetInt32());
    }

    [Fact]
    public async Task Ordrar_som_togs_emot_for_mer_an_30_dagar_sedan_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var opened = await ReceivedOrderAsync("F5-1");
        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);
        await customer.GetAsync($"/api/orders/{opened.OrderId}");

        factory.Clock.Advance(TimeSpan.FromDays(31));

        var followed = await FollowedInAppAsync();
        Assert.Equal(0, followed.GetProperty("followed").GetInt32());
        Assert.Equal(0, followed.GetProperty("orders").GetInt32());
    }

    // En mottagen order med ett lager. Svarar med orderns och lagrets id.
    private async Task<(int OrderId, int BearingId)> ReceivedOrderAsync(string serial)
    {
        var bearingId = (await factory.CreateAndReceiveAsync([serial]))[serial];
        await using var db = DirectDb.Context(factory);
        var orderId = await db.Set<Bearing>().Where(b => b.Id == bearingId).Select(b => b.ReturnOrderId).SingleAsync();
        return (orderId, bearingId);
    }

    private async Task ReceiveAsync(string orderNumber)
    {
        var tech = await factory.CreateLoggedInClientAsync(TestOrders.Technician);
        var order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        var bearingIds = order.GetProperty("bearings").EnumerateArray().Select(b => b.GetProperty("id").GetInt32());
        var response = await tech.PostAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/receive",
            new { receivedBearingIds = bearingIds, extraBearings = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<JsonElement> FollowedInAppAsync()
    {
        var manager = await factory.CreateLoggedInClientAsync(TestOrders.Manager);
        var response = await manager.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("followedInApp");
    }
}