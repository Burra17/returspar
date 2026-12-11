using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Bearings;

namespace Returspar.IntegrationTests;

// US-1.4 Se beslut, skäl och tidslinje för ett lager (#20), med MB-1 för ett annat företag och MB-2 för de
// interna fälten (#38).
public class CustomerBearingTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = TestOrders.Customer;
    private const string Technician = TestOrders.Technician;
    private const string InternalComment = "Kunden har smort för lite, säg inget än";

    [Fact]
    public async Task Ett_skrotat_lager_visar_beslut_skadeklass_skadetyper_och_kommentaren_till_kunden()
    {
        var (orderId, id) = await CreateDecidedAsync("C-1", scrapped: true);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{orderId}/bearings/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bearing = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("C-1", "Scrapped"), (bearing.GetProperty("serialNumber").GetString(), bearing.GetProperty("status").GetString()));
        var decision = bearing.GetProperty("decision");
        Assert.Equal("Scrap", decision.GetProperty("outcome").GetString());
        Assert.Equal(4, decision.GetProperty("damageClass").GetInt32());
        Assert.Equal(["Cracking", "Corrosion"], decision.GetProperty("damageTypes").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal("Spricka i ytterringen", decision.GetProperty("customerComment").GetString());
        Assert.False(bearing.GetProperty("decisionChanged").GetBoolean());
    }

    [Fact]
    public async Task Ett_lager_som_passerat_fyra_steg_visar_alla_fyra_med_datum_och_tid()
    {
        var ids = await factory.CreateAndReceiveAsync(["C-2"]);
        var id = ids["C-2"];
        var received = factory.Clock.GetUtcNow();
        factory.Clock.Advance(TimeSpan.FromMinutes(40));
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await tech.PostAsync($"/api/bearings/{id}/start", null);
        Assert.Equal(HttpStatusCode.Created, (await tech.PostAsJsonAsync($"/api/bearings/{id}/decisions",
            new { damageClass = 1, outcome = "Refurbish" })).StatusCode);
        var inspected = factory.Clock.GetUtcNow();
        factory.Clock.Advance(TimeSpan.FromMinutes(50));
        tech = await factory.CreateLoggedInClientAsync(Technician);
        Assert.Equal(HttpStatusCode.OK, (await tech.PostAsJsonAsync($"/api/bearings/{id}/status",
            new { status = "InProgress" })).StatusCode);
        var inProgress = factory.Clock.GetUtcNow();
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var bearing = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{await OrderIdAsync(id)}/bearings/{id}");

        var steps = bearing.GetProperty("timeline").EnumerateArray().ToList();
        Assert.Equal(["Registered", "Received", "Inspected", "InProgress"], steps.Select(s => s.GetProperty("status").GetString()));
        Assert.Equal([received, inspected, inProgress], steps.Skip(1).Select(s => s.GetProperty("changedAt").GetDateTimeOffset()));
    }

    [Fact]
    public async Task MB2_svaret_saknar_intern_kommentar_motivering_och_tekniker()
    {
        var (orderId, id) = await CreateDecidedAsync("C-3", scrapped: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{orderId}/bearings/{id}");

        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(InternalComment, raw);
        Assert.DoesNotContain("Kunden vill ha det snabbt", raw);
        Assert.DoesNotContain(Technician, raw);
        Assert.DoesNotContain(await factory.UserIdAsync(Technician), raw);
        var bearing = JsonDocument.Parse(raw).RootElement;
        Assert.Equal(
            ["id", "serialNumber", "bearingTypeName", "size", "orderNumber", "status", "decision", "decisionChanged", "timeline"],
            bearing.EnumerateObject().Select(p => p.Name));
        Assert.Equal(["outcome", "damageClass", "damageTypes", "customerComment", "decidedAt"],
            bearing.GetProperty("decision").EnumerateObject().Select(p => p.Name));
        Assert.All(bearing.GetProperty("timeline").EnumerateArray(),
            s => Assert.Equal(["status", "changedAt"], s.EnumerateObject().Select(p => p.Name)));
    }

    [Fact]
    public async Task Ett_lager_utan_beslut_har_inget_beslut_och_sin_tidslinje()
    {
        var id = (await factory.CreateAndReceiveAsync(["C-4"]))["C-4"];
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var bearing = await customer.GetFromJsonAsync<JsonElement>($"/api/orders/{await OrderIdAsync(id)}/bearings/{id}");

        Assert.Equal(JsonValueKind.Null, bearing.GetProperty("decision").ValueKind);
        Assert.Equal(["Registered", "Received"],
            bearing.GetProperty("timeline").EnumerateArray().Select(s => s.GetProperty("status").GetString()));
    }

    [Fact]
    public async Task MB1_ett_annat_foretags_lager_ger_404()
    {
        var (orderId, id) = await CreateDecidedAsync("C-5", scrapped: false);
        var other = await factory.CreateLoggedInClientAsync(TestOrders.OtherCompany);

        var response = await other.GetAsync($"/api/orders/{orderId}/bearings/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("C-5", await response.Content.ReadAsStringAsync());
    }

    // MB-1: teknikerns adress för lagret är bara för personal. Kunden når den inte ens för sitt eget lager.
    [Fact]
    public async Task MB1_kunden_far_403_pa_teknikerns_adress_for_lagret()
    {
        var (_, id) = await CreateDecidedAsync("C-5B", scrapped: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/bearings/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("C-5B", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ett_lager_fran_en_annan_order_ger_404()
    {
        var (_, id) = await CreateDecidedAsync("C-6", scrapped: false);
        var (otherOrderId, _) = await CreateDecidedAsync("C-6B", scrapped: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{otherOrderId}/bearings/{id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Ett_lager_som_inte_finns_ger_404()
    {
        var (orderId, _) = await CreateDecidedAsync("C-7", scrapped: false);
        var customer = await factory.CreateLoggedInClientAsync(Customer);

        var response = await customer.GetAsync($"/api/orders/{orderId}/bearings/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(TestOrders.Technician)]
    [InlineData(TestOrders.Manager)]
    public async Task Bara_kunder_far_oppna_kundens_vy(string email)
    {
        var (orderId, id) = await CreateDecidedAsync("C-8-" + email[..4], scrapped: false);
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await client.GetAsync($"/api/orders/{orderId}/bearings/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // Ett lager med beslut som har en intern kommentar och en motivering för avvikelsen. Med scrapped är beslutet
    // Skrota och lagret är skrotat, annars Reparera trots skadeklass 1. Svarar med orderns och lagrets id.
    private async Task<(int OrderId, int BearingId)> CreateDecidedAsync(string serial, bool scrapped)
    {
        var id = await factory.CreateStartedBearingAsync(serial);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        object decision = scrapped
            ? new
            {
                damageClass = 4,
                outcome = "Scrap",
                damageTypes = new[] { "Cracking", "Corrosion" },
                customerComment = "Spricka i ytterringen",
                internalComment = InternalComment,
            }
            : new
            {
                damageClass = 1,
                outcome = "Repair",
                damageTypes = new[] { "Wear" },
                deviationReason = "Kunden vill ha det snabbt",
                internalComment = InternalComment,
            };
        Assert.Equal(HttpStatusCode.Created,
            (await tech.PostAsJsonAsync($"/api/bearings/{id}/decisions", decision)).StatusCode);
        if (scrapped)
        {
            Assert.Equal(HttpStatusCode.OK,
                (await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { status = "Scrapped" })).StatusCode);
        }

        return (await OrderIdAsync(id), id);
    }

    private async Task<int> OrderIdAsync(int bearingId)
    {
        await using var db = DirectDb.Context(factory);
        return await db.Set<Bearing>().Where(b => b.Id == bearingId).Select(b => b.ReturnOrderId).SingleAsync();
    }
}
