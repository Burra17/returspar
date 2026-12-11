using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// US-3.1 Medianledtid (#30). Varje test flyttar först klockan 60 dagar framåt, så att lagren från de andra
// testerna i klassen ligger utanför de senaste 30 dagarna.
public class DashboardTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Technician = TestOrders.Technician;

    [Fact]
    public async Task Fem_lager_beslutade_efter_1_2_3_4_och_9_dagar_ger_medianen_3()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var ids = await ReceiveAndStartAsync("L1", 5);

        foreach (var (serial, days) in new[] { ("L1-1", 1), ("L1-2", 1), ("L1-3", 1), ("L1-4", 1), ("L1-5", 5) })
        {
            factory.Clock.Advance(TimeSpan.FromDays(days));
            await DecideAsync(ids[serial], "Refurbish");
        }

        var toDecision = (await LeadTimeAsync()).GetProperty("toDecision");
        Assert.Equal(3, toDecision.GetProperty("medianDays").GetDouble());
        Assert.Equal(5, toDecision.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Lager_som_skickats_tillbaka_ger_ett_andra_tal_fran_mottaget()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var ids = await ReceiveAndStartAsync("L2", 3);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        foreach (var id in ids.Values)
        {
            await DecideAsync(id, "Refurbish");
            await MoveAsync(id, "InProgress");
        }

        foreach (var (serial, days) in new[] { ("L2-1", 4), ("L2-2", 1), ("L2-3", 1) })
        {
            factory.Clock.Advance(TimeSpan.FromDays(days));
            await MoveAsync(ids[serial], "ReturnedToCustomer");
        }

        var leadTime = await LeadTimeAsync();
        var toReturned = leadTime.GetProperty("toReturned");
        Assert.Equal(6, toReturned.GetProperty("medianDays").GetDouble());
        Assert.Equal(3, toReturned.GetProperty("count").GetInt32());
        Assert.Equal(1, leadTime.GetProperty("toDecision").GetProperty("medianDays").GetDouble());
        Assert.Equal(30, leadTime.GetProperty("periodDays").GetInt32());
    }

    [Fact]
    public async Task Farre_an_tre_beslut_ger_for_lite_data()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var ids = await ReceiveAndStartAsync("L3", 2);
        factory.Clock.Advance(TimeSpan.FromDays(2));
        foreach (var id in ids.Values)
        {
            await DecideAsync(id, "Scrap");
        }

        var leadTime = await LeadTimeAsync();
        var toDecision = leadTime.GetProperty("toDecision");
        Assert.Equal(JsonValueKind.Null, toDecision.GetProperty("medianDays").ValueKind);
        Assert.Equal(2, toDecision.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Null, leadTime.GetProperty("toReturned").GetProperty("medianDays").ValueKind);
        Assert.Equal(0, leadTime.GetProperty("toReturned").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Beslut_aldre_an_30_dagar_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var ids = await ReceiveAndStartAsync("L4", 3);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        foreach (var id in ids.Values)
        {
            await DecideAsync(id, "Refurbish");
        }

        factory.Clock.Advance(TimeSpan.FromDays(31));

        Assert.Equal(0, (await LeadTimeAsync()).GetProperty("toDecision").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Lager_som_inte_ar_beslutade_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        await ReceiveAndStartAsync("L5", 4);
        factory.Clock.Advance(TimeSpan.FromDays(3));

        Assert.Equal(0, (await LeadTimeAsync()).GetProperty("toDecision").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Lager_som_inte_stod_pa_ordern_raknas_med()
    {
        factory.Clock.Advance(TimeSpan.FromDays(60));
        var ids = await ReceiveAndStartAsync("L6", 2, unannounced: "L6-X");
        factory.Clock.Advance(TimeSpan.FromDays(2));
        foreach (var id in ids.Values)
        {
            await DecideAsync(id, "Refurbish");
        }

        var toDecision = (await LeadTimeAsync()).GetProperty("toDecision");
        Assert.Equal(3, toDecision.GetProperty("count").GetInt32());
        Assert.Equal(2, toDecision.GetProperty("medianDays").GetDouble());
    }

    [Theory]
    [InlineData(TestOrders.Customer)]
    [InlineData(TestOrders.Technician)]
    public async Task MB2_kund_och_tekniker_far_403(string email)
    {
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await client.GetAsync("/api/dashboard");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // Lagren tas emot nu och teknikern startar dem. Svarar med lagrens id per serienummer.
    private async Task<Dictionary<string, int>> ReceiveAndStartAsync(string prefix, int count, string? unannounced = null)
    {
        var ids = await factory.CreateAndReceiveAsync(
            Enumerable.Range(1, count).Select(i => $"{prefix}-{i}").ToArray(),
            unannouncedSerials: unannounced is null ? null : [unannounced]);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        foreach (var id in ids.Values)
        {
            Assert.Equal(HttpStatusCode.OK, (await tech.PostAsync($"/api/bearings/{id}/start", null)).StatusCode);
        }

        return ids;
    }

    // Ny inloggning för varje steg: klockan flyttas mer än en tokens livslängd mellan stegen.
    private async Task DecideAsync(int id, string outcome)
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        object decision = outcome == "Scrap"
            ? new { damageClass = 4, outcome, damageTypes = new[] { "Cracking" } }
            : new { damageClass = 1, outcome };
        Assert.Equal(HttpStatusCode.Created,
            (await tech.PostAsJsonAsync($"/api/bearings/{id}/decisions", decision)).StatusCode);
    }

    private async Task MoveAsync(int id, string status)
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        Assert.Equal(HttpStatusCode.OK,
            (await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { status })).StatusCode);
    }

    private async Task<JsonElement> LeadTimeAsync()
    {
        var manager = await factory.CreateLoggedInClientAsync(TestOrders.Manager);
        var response = await manager.GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("leadTime");
    }
}
