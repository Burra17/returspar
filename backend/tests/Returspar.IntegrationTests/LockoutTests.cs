using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// MB-6 Gissa lösenord (#42): kontot låses efter fem fel lösenord i rad.
// Använder tekniker2, som inga andra tester loggar in med.
public class LockoutTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Account = "tekniker2@returspar.example";

    [Fact]
    public async Task Efter_fem_fel_losenord_ar_kontot_last_och_svaret_detsamma()
    {
        HttpResponseMessage wrong = null!;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            wrong = await LogInAsync(Account, "fel-losenord-123");
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var correct = await LogInAsync(Account, PostgresApiFactory.SeedPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        // Samma text som vid fel lösenord, så att ingen kan se att kontot finns och är låst.
        Assert.Equal(await DetailAsync(wrong), await DetailAsync(correct));
    }

    [Fact]
    public async Task Lasningen_galler_bara_det_kontot()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LogInAsync(Account, "fel-losenord-123");
        }

        var otherAccount = await LogInAsync("kund@bergsbruk.example", PostgresApiFactory.SeedPassword);

        Assert.Equal(HttpStatusCode.OK, otherAccount.StatusCode);
    }

    private Task<HttpResponseMessage> LogInAsync(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<string?> DetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
}
