using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// US-4.1 Logga in (#34)
public class LoginTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Theory]
    [InlineData("kund@nordverk.example", "Kund")]
    [InlineData("tekniker1@returspar.example", "Tekniker")]
    [InlineData("chef@returspar.example", "Centrumchef")]
    public async Task Inloggad_anvandare_far_sin_roll(string email, string expectedRole)
    {
        var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email, password = PostgresApiFactory.SeedPassword });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = tokens.GetProperty("accessToken").GetString();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expectedRole, user.GetProperty("role").GetString());
    }

    // #87: headern visar kundens företag. Tekniker och centrumchef hör inte till något kundföretag.
    [Theory]
    [InlineData("kund@nordverk.example", "Nordverk AB")]
    [InlineData("tekniker1@returspar.example", null)]
    [InlineData("chef@returspar.example", null)]
    public async Task Inloggad_anvandare_far_sitt_foretag(string email, string? expectedCompany)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email, password = PostgresApiFactory.SeedPassword });
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<JsonElement>();
        var company = user.GetProperty("customerName");
        Assert.Equal(expectedCompany, company.ValueKind == JsonValueKind.Null ? null : company.GetString());
    }

    [Fact]
    public async Task Fel_losenord_och_okand_epost_ger_samma_svar()
    {
        var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "kund@nordverk.example", password = "helt-fel-losenord-123" });
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login",
            new { email = "finns-inte@example.com", password = PostgresApiFactory.SeedPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);

        var wrongPasswordBody = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>();
        var unknownEmailBody = await unknownEmail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Fel e-post eller lösenord", wrongPasswordBody.GetProperty("detail").GetString());
        Assert.Equal("Fel e-post eller lösenord", unknownEmailBody.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Skyddat_api_utan_token_svarar_401()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        // Alla fel ska följa ProblemDetails (docs/06), även när det är ramverket som nekar.
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(401, problem.GetProperty("status").GetInt32());
    }

    [Theory]
    [InlineData("kund@nordverk.example", true)]
    [InlineData("tekniker1@returspar.example", false)]
    public async Task Bara_kunder_har_ett_kundforetag(string email, bool hasCustomer)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login",
            new { email, password = PostgresApiFactory.SeedPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var user = await me.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = user.GetProperty("customerId");
        Assert.Equal(hasCustomer, customerId.ValueKind == JsonValueKind.Number);
    }
}
