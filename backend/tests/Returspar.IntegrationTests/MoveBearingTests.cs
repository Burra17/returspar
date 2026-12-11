using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Inspection;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Inspection;

namespace Returspar.IntegrationTests;

// US-2.6 Flytta lagret genom stegen (#29), med MB-3 för en kollegas lager.
public class MoveBearingTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Technician = TestOrders.Technician;
    private const string Colleague = TestOrders.Colleague;

    [Fact]
    public async Task Renovera_och_Starta_arbete_ger_under_arbete_med_tidpunkt()
    {
        var id = await factory.CreateDecidedBearingAsync("M-1A");
        factory.Clock.Advance(TimeSpan.FromHours(2));
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, id, "InProgress");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bearing = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", bearing.GetProperty("status").GetString());
        Assert.Equal(factory.Clock.GetUtcNow(), bearing.GetProperty("statusChangedAt").GetDateTimeOffset());
        await using var db = DirectDb.Context(factory);
        var change = await db.Set<StatusChange>().Where(c => c.BearingId == id).OrderByDescending(c => c.Id).FirstAsync();
        Assert.Equal((BearingStatus.Inspected, BearingStatus.InProgress, factory.Clock.GetUtcNow()),
            (change.FromStatus!.Value, change.ToStatus, change.ChangedAt));
    }

    [Fact]
    public async Task Under_arbete_och_Skicka_tillbaka_ger_skickad_tillbaka_med_tidpunkt()
    {
        var id = await factory.CreateDecidedBearingAsync("M-2A", outcome: "Repair");
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await MoveAsync(tech, id, "InProgress");
        factory.Clock.Advance(TimeSpan.FromDays(3));
        tech = await factory.CreateLoggedInClientAsync(Technician); // Den förra token har gått ut.

        var response = await MoveAsync(tech, id, "ReturnedToCustomer");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bearing = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ReturnedToCustomer", bearing.GetProperty("status").GetString());
        Assert.Equal(factory.Clock.GetUtcNow(), bearing.GetProperty("statusChangedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Skrota_avslutas_som_skrotad_utan_under_arbete()
    {
        var id = await factory.CreateDecidedBearingAsync("M-3A", outcome: "Scrap");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, id, "Scrapped");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = DirectDb.Context(factory);
        Assert.Equal(
            [BearingStatus.Registered, BearingStatus.Received, BearingStatus.Inspected, BearingStatus.Scrapped],
            await db.Set<StatusChange>().Where(c => c.BearingId == id).OrderBy(c => c.Id).Select(c => c.ToStatus).ToListAsync());
    }

    [Fact]
    public async Task Mottaget_lager_som_satts_till_skickad_tillbaka_ger_409()
    {
        var id = await factory.CreateStartedBearingAsync("M-4A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, id, "ReturnedToCustomer");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Received", (await GetAsync(tech, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Ett_steg_som_inte_foljer_beslutet_ger_409()
    {
        var id = await factory.CreateDecidedBearingAsync("M-5A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, id, "Scrapped");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Inspected", (await GetAsync(tech, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task MB3_en_kollegas_lager_ger_403_och_ar_oforandrat()
    {
        var id = await factory.CreateDecidedBearingAsync("M-6A", decidedBy: Colleague);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, id, "InProgress");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(Colleague, problem.GetProperty("detail").GetString());
        Assert.Equal("Inspected", (await GetAsync(tech, id)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task MB3_en_kollegas_lager_ger_403_aven_utan_steg()
    {
        var id = await factory.CreateDecidedBearingAsync("M-6B", decidedBy: Colleague);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Okant_lager_utan_steg_ger_404()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.PostAsJsonAsync("/api/bearings/999999/status", new { });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(TestOrders.Customer)]
    [InlineData(TestOrders.Manager)]
    public async Task Bara_tekniker_far_flytta_lagret(string email)
    {
        var id = await factory.CreateDecidedBearingAsync("M-7A-" + email[..4]);
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await MoveAsync(client, id, "InProgress");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Utan_steg_eller_med_okant_steg_ger_400()
    {
        var id = await factory.CreateDecidedBearingAsync("M-8A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var missing = await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { });
        var unknown = await MoveAsync(tech, id, "Smalt");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var errors = (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Contains("Välj nästa steg.", errors.GetProperty("status").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task Okant_lager_ger_404()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await MoveAsync(tech, 999999, "InProgress");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Mina_i_arbete_visar_inspekterade_och_under_arbete_men_inte_avslutade_eller_kollegors()
    {
        var inspected = await factory.CreateDecidedBearingAsync("M-9A");
        var inProgress = await factory.CreateDecidedBearingAsync("M-9B");
        var returned = await factory.CreateDecidedBearingAsync("M-9C");
        var colleagues = await factory.CreateDecidedBearingAsync("M-9D", decidedBy: Colleague);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await MoveAsync(tech, returned, "InProgress");
        await MoveAsync(tech, returned, "ReturnedToCustomer");
        factory.Clock.Advance(TimeSpan.FromDays(2));
        tech = await factory.CreateLoggedInClientAsync(Technician); // Den förra token har gått ut.
        await MoveAsync(tech, inProgress, "InProgress");

        var queue = await tech.GetFromJsonAsync<JsonElement>("/api/bearings/queue");

        var cards = queue.GetProperty("inProgress").EnumerateArray()
            .Where(c => c.GetProperty("serialNumber").GetString()!.StartsWith("M-9")).ToList();
        Assert.Equal(["M-9A", "M-9B"], cards.Select(c => c.GetProperty("serialNumber").GetString()));
        Assert.Equal(["Inspected", "InProgress"], cards.Select(c => c.GetProperty("status").GetString()));
        Assert.Equal([2, 0], cards.Select(c => c.GetProperty("daysInStatus").GetInt32()));
        Assert.DoesNotContain(queue.GetProperty("inProgress").EnumerateArray(),
            c => c.GetProperty("bearingId").GetInt32() is var b && (b == returned || b == colleagues));
        Assert.Equal(inspected, cards[0].GetProperty("bearingId").GetInt32());
    }

    [Fact]
    public async Task Tva_flyttar_samtidigt_ger_409_for_den_som_sparar_sist()
    {
        var id = await factory.CreateDecidedBearingAsync("M-10A");
        var technicianId = await factory.UserIdAsync(Technician);
        var service = new InspectionService(
            DirectDb.Context(factory, new RunBeforeFirstSaveInterceptor(() => MoveDirectlyAsync(id, technicianId))),
            new RecordDecisionValidator(),
            new MoveBearingValidator(),
            TimeProvider.System);

        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => service.MoveAsync(id,
            new MoveBearingRequest(BearingStatus.InProgress), technicianId, default));

        await using var db = DirectDb.Context(factory);
        Assert.Single(await db.Set<StatusChange>()
            .Where(c => c.BearingId == id && c.ToStatus == BearingStatus.InProgress).ToListAsync());
    }

    // Som ett dubbelklick: samma tekniker flyttar lagret precis innan.
    private async Task MoveDirectlyAsync(int bearingId, string technicianId)
    {
        await using var db = DirectDb.Context(factory);
        var bearing = await db.Set<Bearing>().Include(b => b.Decisions).SingleAsync(b => b.Id == bearingId);
        bearing.MoveTo(BearingStatus.InProgress, technicianId, factory.Clock.GetUtcNow());
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> MoveAsync(HttpClient client, int bearingId, string status) =>
        client.PostAsJsonAsync($"/api/bearings/{bearingId}/status", new { status });

    private static Task<JsonElement> GetAsync(HttpClient client, int bearingId) =>
        client.GetFromJsonAsync<JsonElement>($"/api/bearings/{bearingId}");
}
