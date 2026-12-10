using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Application.Inspection;
using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Infrastructure.Inspection;

namespace Returspar.IntegrationTests;

// US-2.2 Registrera beslut (#25), MB-3 (#39) och andra kriteriet i MB-5 (#41).
public class RecordDecisionTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Technician = TestOrders.Technician;
    private const string Colleague = TestOrders.Colleague;

    [Fact]
    public async Task Skadeklass_2_med_foreslaget_beslut_ger_201_och_status_inspekterad_med_tidpunkt()
    {
        var id = await factory.CreateStartedBearingAsync("D-1A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { damageClass = 2, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith($"/api/bearings/{id}", response.Headers.Location?.ToString());
        var bearing = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Inspected", bearing.GetProperty("status").GetString());
        var decision = bearing.GetProperty("currentDecision");
        Assert.Equal(2, decision.GetProperty("damageClass").GetInt32());
        Assert.Equal("Refurbish", decision.GetProperty("outcome").GetString());
        Assert.Equal(factory.Clock.GetUtcNow(), decision.GetProperty("decidedAt").GetDateTimeOffset());

        await using var db = DirectDb.Context(factory);
        var change = await db.Set<StatusChange>().Where(c => c.BearingId == id)
            .OrderByDescending(c => c.Id).FirstAsync();
        Assert.Equal((BearingStatus.Received, BearingStatus.Inspected, factory.Clock.GetUtcNow()),
            (change.FromStatus!.Value, change.ToStatus, change.ChangedAt));
    }

    [Fact]
    public async Task Lagret_lamnar_arbetskon_efter_beslutet()
    {
        var id = await factory.CreateStartedBearingAsync("D-2A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        await DecideAsync(tech, id, new { damageClass = 1, outcome = "Refurbish" });

        var queue = await tech.GetFromJsonAsync<JsonElement>("/api/bearings/queue");
        Assert.DoesNotContain(queue.GetProperty("mine").EnumerateArray(), c => c.GetProperty("bearingId").GetInt32() == id);
    }

    [Fact]
    public async Task Avvikelse_utan_motivering_ger_400_vid_faltet_och_inget_sparas()
    {
        var id = await factory.CreateStartedBearingAsync("D-3A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { damageClass = 4, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Skriv varför du avviker.", await ErrorsAsync(response, "deviationReason"));
        await AssertNotDecidedAsync(tech, id);
    }

    [Fact]
    public async Task Avvikelse_med_motivering_sparas()
    {
        var id = await factory.CreateStartedBearingAsync("D-4A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id,
            new { damageClass = 4, outcome = "Refurbish", deviationReason = "Bara ytrost, kunden vill renovera." });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var decision = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("currentDecision");
        Assert.Equal("Bara ytrost, kunden vill renovera.", decision.GetProperty("deviationReason").GetString());
    }

    [Fact]
    public async Task Beslut_utan_skadeklass_ger_400_och_inget_sparas()
    {
        var id = await factory.CreateStartedBearingAsync("D-5A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Välj skadeklass.", await ErrorsAsync(response, "damageClass"));
        await AssertNotDecidedAsync(tech, id);
    }

    [Theory]
    [InlineData("Scrap", 4)]
    [InlineData("Repair", 3)]
    public async Task Skrota_eller_Reparera_utan_skadetyp_ger_400_och_inget_sparas(string outcome, int damageClass)
    {
        var id = await factory.CreateStartedBearingAsync("D-6" + outcome);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { damageClass, outcome, damageTypes = Array.Empty<string>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Välj minst en skadetyp.", await ErrorsAsync(response, "damageTypes"));
        await AssertNotDecidedAsync(tech, id);
    }

    [Fact]
    public async Task Okant_beslut_eller_skadetyp_ger_400()
    {
        var id = await factory.CreateStartedBearingAsync("D-7A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var outcome = await DecideAsync(tech, id, new { damageClass = 1, outcome = "Smalt" });
        var damage = await DecideAsync(tech, id, new { damageClass = 4, outcome = "Scrap", damageTypes = new[] { "Rost" } });

        Assert.Equal(HttpStatusCode.BadRequest, outcome.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, damage.StatusCode);
        await AssertNotDecidedAsync(tech, id);
    }

    [Fact]
    public async Task Skadetyper_och_bada_kommentarerna_sparas_och_syns_for_teknikern()
    {
        var id = await factory.CreateStartedBearingAsync("D-8A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        await DecideAsync(tech, id, new
        {
            damageClass = 4,
            outcome = "Scrap",
            damageTypes = new[] { "Cracking", "Corrosion" },
            customerComment = "Sprickor i ytterringen.",
            internalComment = "Kolla leverantörens härdning.",
        });

        var decision = (await tech.GetFromJsonAsync<JsonElement>($"/api/bearings/{id}")).GetProperty("currentDecision");
        Assert.Equal(["Cracking", "Corrosion"],
            decision.GetProperty("damageTypes").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal("Sprickor i ytterringen.", decision.GetProperty("customerComment").GetString());
        Assert.Equal("Kolla leverantörens härdning.", decision.GetProperty("internalComment").GetString());
    }

    [Fact]
    public async Task Teknikern_ser_lagret_med_order_kund_och_agare()
    {
        var id = await factory.CreateStartedBearingAsync("D-9A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.GetAsync($"/api/bearings/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bearing = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("D-9A", bearing.GetProperty("serialNumber").GetString());
        Assert.Equal("Received", bearing.GetProperty("status").GetString());
        Assert.Equal("Nordverk AB", bearing.GetProperty("customerName").GetString());
        Assert.StartsWith("RO-", bearing.GetProperty("orderNumber").GetString());
        Assert.Equal(Technician, bearing.GetProperty("ownerEmail").GetString());
        Assert.Equal(await factory.UserIdAsync(Technician), bearing.GetProperty("ownerId").GetString());
        Assert.Equal(JsonValueKind.Null, bearing.GetProperty("currentDecision").ValueKind);
    }

    [Fact]
    public async Task MB3_en_kollegas_lager_ger_403_och_beslutet_ar_oforandrat()
    {
        var id = await factory.CreateStartedBearingAsync("D-10A", startedBy: Colleague);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { damageClass = 1, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(Colleague, problem.GetProperty("detail").GetString());
        await AssertNotDecidedAsync(tech, id);
    }

    [Fact]
    public async Task MB3_en_kollegas_lager_med_beslut_ger_403_och_beslutet_ar_oforandrat()
    {
        var id = await factory.CreateStartedBearingAsync("D-15A", startedBy: Colleague);
        var colleague = await factory.CreateLoggedInClientAsync(Colleague);
        Assert.Equal(HttpStatusCode.Created,
            (await DecideAsync(colleague, id, new { damageClass = 1, outcome = "Refurbish" })).StatusCode);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id,
            new { damageClass = 4, outcome = "Scrap", damageTypes = new[] { "Cracking" } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var decision = (await tech.GetFromJsonAsync<JsonElement>($"/api/bearings/{id}")).GetProperty("currentDecision");
        Assert.Equal(1, decision.GetProperty("damageClass").GetInt32());
    }

    [Fact]
    public async Task En_kollega_som_skickar_ett_ofullstandigt_beslut_far_403_och_inte_400()
    {
        var id = await factory.CreateStartedBearingAsync("D-16A", startedBy: Colleague);
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Ett_ofullstandigt_beslut_pa_ett_beslutat_lager_ger_409_och_inte_400()
    {
        var id = await factory.CreateStartedBearingAsync("D-17A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await DecideAsync(tech, id, new { damageClass = 1, outcome = "Refurbish" });

        var response = await DecideAsync(tech, id, new { outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Ett_lager_som_ingen_har_startat_ger_403()
    {
        var id = (await factory.CreateAndReceiveAsync(["D-11A"]))["D-11A"];
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await DecideAsync(tech, id, new { damageClass = 1, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNotDecidedAsync(tech, id);
    }

    [Fact]
    public async Task Ett_andra_beslut_ger_409_och_det_forsta_galler()
    {
        var id = await factory.CreateStartedBearingAsync("D-12A");
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        await DecideAsync(tech, id, new { damageClass = 1, outcome = "Refurbish" });

        var second = await DecideAsync(tech, id, new { damageClass = 3, outcome = "Repair", damageTypes = new[] { "Wear" } });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var decision = (await tech.GetFromJsonAsync<JsonElement>($"/api/bearings/{id}")).GetProperty("currentDecision");
        Assert.Equal(1, decision.GetProperty("damageClass").GetInt32());
    }

    [Theory]
    [InlineData(TestOrders.Customer)]
    [InlineData(TestOrders.Manager)]
    public async Task MB5_bara_tekniker_far_fatta_beslut(string email)
    {
        var id = await factory.CreateStartedBearingAsync("D-13A-" + email[..4]);
        var client = await factory.CreateLoggedInClientAsync(email);

        var response = await DecideAsync(client, id, new { damageClass = 1, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await AssertNotDecidedAsync(await factory.CreateLoggedInClientAsync(Technician), id);
    }

    [Fact]
    public async Task Okant_lager_ger_404()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var get = await tech.GetAsync("/api/bearings/999999");
        var decide = await DecideAsync(tech, 999999, new { damageClass = 1, outcome = "Refurbish" });

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, decide.StatusCode);
    }

    [Fact]
    public async Task Tva_sparningar_samtidigt_ger_409_for_den_som_sparar_sist()
    {
        var id = await factory.CreateStartedBearingAsync("D-14A");
        var technicianId = await factory.UserIdAsync(Technician);
        var service = new InspectionService(
            DirectDb.Context(factory, new RunBeforeFirstSaveInterceptor(() => DecideDirectlyAsync(id, technicianId))),
            new RecordDecisionValidator(),
            new MoveBearingValidator(),
            TimeProvider.System);

        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() => service.DecideAsync(id,
            new RecordDecisionRequest(3, DecisionOutcome.Repair, [DamageType.Wear], null, null, null),
            technicianId, default));

        await using var db = DirectDb.Context(factory);
        var decision = await db.Set<Decision>().SingleAsync(d => d.BearingId == id);
        Assert.Equal(1, decision.DamageClass);
    }

    // Som ett dubbelklick: samma tekniker sparar ett annat beslut precis innan.
    private async Task DecideDirectlyAsync(int bearingId, string technicianId)
    {
        await using var db = DirectDb.Context(factory);
        var bearing = await db.Set<Bearing>().Include(b => b.Decisions).SingleAsync(b => b.Id == bearingId);
        bearing.Decide(new NewDecision(1, DecisionOutcome.Refurbish, [], null, null, null), technicianId,
            factory.Clock.GetUtcNow());
        await db.SaveChangesAsync();
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, int bearingId, object decision) =>
        client.PostAsJsonAsync($"/api/bearings/{bearingId}/decisions", decision);

    private static async Task<IEnumerable<string?>> ErrorsAsync(HttpResponseMessage response, string field)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        return problem.GetProperty("errors").GetProperty(field).EnumerateArray().Select(e => e.GetString());
    }

    private static async Task AssertNotDecidedAsync(HttpClient technician, int bearingId)
    {
        var bearing = await technician.GetFromJsonAsync<JsonElement>($"/api/bearings/{bearingId}");
        Assert.Equal("Received", bearing.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, bearing.GetProperty("currentDecision").ValueKind);
    }
}
