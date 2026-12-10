using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.WorkQueue;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.WorkQueue;

namespace Returspar.IntegrationTests;

// US-2.4 Arbetskö (#27) och Starta (UC-3 steg 2).
public class WorkQueueTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Customer = "kund@nordverk.example";
    private const string Technician = "tekniker1@returspar.example";
    private const string Colleague = "tekniker2@returspar.example";

    [Fact]
    public async Task Mottagna_lager_visas_aldst_forst_med_antal_dagar()
    {
        await CreateAndReceiveAsync(["Q-1A"]);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        await CreateAndReceiveAsync(["Q-1B"]);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        await CreateAndReceiveAsync(["Q-1C"]);
        factory.Clock.Advance(TimeSpan.FromDays(2).Add(TimeSpan.FromHours(5)));
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var queue = await QueueAsync(tech);

        var ours = Cards(queue, "waiting").Where(c => Serial(c).StartsWith("Q-1")).ToList();
        Assert.Equal(["Q-1A", "Q-1B", "Q-1C"], ours.Select(Serial));
        Assert.Equal([4, 3, 2], ours.Select(c => c.GetProperty("daysWaiting").GetInt32()));
        Assert.Equal("Nordverk AB", ours[0].GetProperty("customerName").GetString());
        Assert.False(string.IsNullOrEmpty(ours[0].GetProperty("bearingTypeName").GetString()));
        Assert.StartsWith("RO-", ours[0].GetProperty("orderNumber").GetString());
    }

    [Fact]
    public async Task Starta_flyttar_lagret_till_mina_paborjade()
    {
        var ids = await CreateAndReceiveAsync(["Q-2A"]);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsync($"/api/bearings/{ids["Q-2A"]}/start", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var queue = await QueueAsync(tech);
        var mine = Assert.Single(Cards(queue, "mine"), c => Serial(c) == "Q-2A");
        Assert.Equal(factory.Clock.GetUtcNow(), mine.GetProperty("startedAt").GetDateTimeOffset());
        Assert.DoesNotContain(Cards(queue, "waiting"), c => Serial(c) == "Q-2A");
    }

    [Fact]
    public async Task Samma_tekniker_kan_starta_igen_for_att_fortsatta()
    {
        var ids = await CreateAndReceiveAsync(["Q-3A"]);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await tech.PostAsync($"/api/bearings/{ids["Q-3A"]}/start", null);

        var again = await tech.PostAsync($"/api/bearings/{ids["Q-3A"]}/start", null);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task En_kollegas_paborjade_lager_visas_inte_i_min_ko()
    {
        var ids = await CreateAndReceiveAsync(["Q-4A"]);
        var colleague = await factory.CreateLoggedInClientAsync(Colleague);
        Assert.Equal(HttpStatusCode.OK, (await colleague.PostAsync($"/api/bearings/{ids["Q-4A"]}/start", null)).StatusCode);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var queue = await QueueAsync(tech);

        Assert.DoesNotContain(Cards(queue, "mine"), c => Serial(c) == "Q-4A");
        Assert.DoesNotContain(Cards(queue, "waiting"), c => Serial(c) == "Q-4A");
        Assert.Single(Cards(await QueueAsync(colleague), "mine"), c => Serial(c) == "Q-4A");
    }

    [Fact]
    public async Task Lager_som_en_kollega_ager_ger_403_med_vem_som_ager_det()
    {
        var ids = await CreateAndReceiveAsync(["Q-5A"]);
        var colleague = await factory.CreateLoggedInClientAsync(Colleague);
        await colleague.PostAsync($"/api/bearings/{ids["Q-5A"]}/start", null);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsync($"/api/bearings/{ids["Q-5A"]}/start", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(Colleague, problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Lager_som_inte_ar_mottaget_ger_409()
    {
        var ids = await CreateAndReceiveAsync(["Q-6A", "Q-6B"], receivedSerials: ["Q-6A"]);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsync($"/api/bearings/{ids["Q-6B"]}/start", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(Cards(await QueueAsync(tech), "waiting"), c => Serial(c) == "Q-6B");
    }

    [Fact]
    public async Task En_kollegas_lager_som_inte_langre_ar_mottaget_ger_409_och_inte_403()
    {
        var ids = await CreateAndReceiveAsync(["Q-9A"]);
        var colleague = await factory.CreateLoggedInClientAsync(Colleague);
        await colleague.PostAsync($"/api/bearings/{ids["Q-9A"]}/start", null);
        // Som efter ett beslut (US-2.2): ägaren finns kvar, men lagret har gått vidare i flödet.
        await using (var db = DirectDb.Context(factory))
        {
            await db.Set<Bearing>().Where(b => b.Id == ids["Q-9A"])
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BearingStatus.Missing));
        }
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsync($"/api/bearings/{ids["Q-9A"]}/start", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Okant_lager_ger_404()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsync("/api/bearings/999999/start", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(Customer)]
    [InlineData("chef@returspar.example")]
    public async Task Bara_tekniker_ser_kon_och_far_starta(string email)
    {
        var ids = await CreateAndReceiveAsync(["Q-7A-" + email[..4]]);
        var client = await factory.CreateLoggedInClientAsync(email);

        var queue = await client.GetAsync("/api/bearings/queue");
        var start = await client.PostAsync($"/api/bearings/{ids.Values.Single()}/start", null);

        Assert.Equal(HttpStatusCode.Forbidden, queue.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, start.StatusCode);
    }

    [Fact]
    public async Task Tva_tekniker_som_startar_samtidigt_ger_409_for_den_som_sparar_sist()
    {
        var ids = await CreateAndReceiveAsync(["Q-8A"]);
        var bearingId = ids["Q-8A"];
        var (technicianId, colleagueId) = (await UserIdAsync(Technician), await UserIdAsync(Colleague));
        var service = new WorkQueueService(
            DirectDb.Context(factory, new RunBeforeFirstSaveInterceptor(() => StartAsColleagueAsync(bearingId, colleagueId))),
            TimeProvider.System);

        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            service.StartAsync(bearingId, technicianId, default));

        await using var db = DirectDb.Context(factory);
        Assert.Equal(colleagueId, (await db.Set<Bearing>().SingleAsync(b => b.Id == bearingId)).OwnerId);
    }

    // Kunden skickar en order och teknikern tar emot de angivna lagren (alla om inget anges).
    // Svarar med lagrens id per serienummer.
    private async Task<Dictionary<string, int>> CreateAndReceiveAsync(string[] serials, string[]? receivedSerials = null)
    {
        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = serials.Select(s => new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = s }),
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orderNumber = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString();

        var tech = await factory.CreateLoggedInClientAsync(Technician);
        var order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        var ids = order.GetProperty("bearings").EnumerateArray()
            .ToDictionary(b => b.GetProperty("serialNumber").GetString()!, b => b.GetProperty("id").GetInt32());
        var received = (receivedSerials ?? serials).Select(s => ids[s]).ToArray();
        var response = await tech.PostAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/receive",
            new { receivedBearingIds = received, extraBearings = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ids;
    }

    private async Task StartAsColleagueAsync(int bearingId, string colleagueId)
    {
        await using var db = DirectDb.Context(factory);
        var bearing = await db.Set<Bearing>().SingleAsync(b => b.Id == bearingId);
        bearing.Start(colleagueId, factory.Clock.GetUtcNow());
        await db.SaveChangesAsync();
    }

    private async Task<string> UserIdAsync(string email)
    {
        await using var db = DirectDb.Context(factory);
        return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }

    private static async Task<JsonElement> QueueAsync(HttpClient client) =>
        await client.GetFromJsonAsync<JsonElement>("/api/bearings/queue");

    private static IEnumerable<JsonElement> Cards(JsonElement queue, string list) =>
        queue.GetProperty(list).EnumerateArray();

    private static string Serial(JsonElement card) => card.GetProperty("serialNumber").GetString()!;
}
