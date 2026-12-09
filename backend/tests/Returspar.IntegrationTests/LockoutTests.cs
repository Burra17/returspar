using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// MB-6 Gissa lösenord (#42): kontot låses efter fem fel lösenord i rad.
// Varje test använder ett eget konto, så att ett konto som ett annat test redan låst inte gör testet grönt.
public class LockoutTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string WrongPassword = "fel-losenord-123";

    [Fact]
    public async Task Efter_fem_fel_losenord_ar_kontot_last_och_svaret_detsamma()
    {
        const string account = "tekniker2@returspar.example";
        HttpResponseMessage wrong = null!;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            wrong = await LogInAsync(account, WrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var correct = await LogInAsync(account, PostgresApiFactory.SeedPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, correct.StatusCode);
        // Samma text som vid fel lösenord, så att ingen kan se att kontot finns och är låst.
        Assert.Equal(await DetailAsync(wrong), await DetailAsync(correct));
    }

    [Fact]
    public async Task Lasningen_galler_bara_det_kontot()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await LogInAsync("chef@returspar.example", WrongPassword);
        }

        var otherAccount = await LogInAsync("kund@bergsbruk.example", PostgresApiFactory.SeedPassword);

        Assert.Equal(HttpStatusCode.OK, otherAccount.StatusCode);
    }

    [Fact]
    public async Task Bara_fel_i_rad_raknas()
    {
        // "Fem fel lösenord i rad": en lyckad inloggning emellan nollställer räknaren.
        const string account = "tekniker1@returspar.example";
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await LogInAsync(account, WrongPassword);
        }
        Assert.Equal(HttpStatusCode.OK, (await LogInAsync(account, PostgresApiFactory.SeedPassword)).StatusCode);
        await LogInAsync(account, WrongPassword);

        var correct = await LogInAsync(account, PostgresApiFactory.SeedPassword);

        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
    }

    private Task<HttpResponseMessage> LogInAsync(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<string?> DetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
}
