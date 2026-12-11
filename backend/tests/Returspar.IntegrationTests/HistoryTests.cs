using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// MB-4 Skriva över historiken (#40). Ett avslutat lager tar inte emot nya beslut, och historiken har ingen
// adress för att ta bort något.
public class HistoryTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Technician = TestOrders.Technician;

    [Theory]
    [InlineData("Scrap", "Scrapped")]
    [InlineData("Refurbish", "ReturnedToCustomer")]
    public async Task MB4_ett_avslutat_lager_ger_409_vid_nytt_beslut_och_ar_oforandrat(string outcome, string finalStatus)
    {
        var id = await factory.CreateDecidedBearingAsync($"H-1-{finalStatus}", outcome);
        var tech = await factory.CreateLoggedInClientAsync(Technician);
        if (finalStatus == "ReturnedToCustomer")
        {
            await MoveAsync(tech, id, "InProgress");
        }

        await MoveAsync(tech, id, finalStatus);

        var response = await tech.PostAsJsonAsync($"/api/bearings/{id}/decisions",
            new { damageClass = 2, outcome = "Repair", damageTypes = new[] { "Wear" } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var bearing = await tech.GetFromJsonAsync<JsonElement>($"/api/bearings/{id}");
        Assert.Equal(finalStatus, bearing.GetProperty("status").GetString());
        Assert.Equal(outcome, bearing.GetProperty("currentDecision").GetProperty("outcome").GetString());
    }

    [Theory]
    [InlineData("decisions")]
    [InlineData("status")]
    public async Task MB4_det_finns_ingen_adress_for_att_ta_bort_historiken(string path)
    {
        var id = await factory.CreateDecidedBearingAsync($"H-2-{path}");
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        var response = await tech.DeleteAsync($"/api/bearings/{id}/{path}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        var bearing = await tech.GetFromJsonAsync<JsonElement>($"/api/bearings/{id}");
        Assert.Equal("Inspected", bearing.GetProperty("status").GetString());
        Assert.Equal("Refurbish", bearing.GetProperty("currentDecision").GetProperty("outcome").GetString());
    }

    private static async Task MoveAsync(HttpClient tech, int id, string status) =>
        Assert.Equal(HttpStatusCode.OK,
            (await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { status })).StatusCode);
}
