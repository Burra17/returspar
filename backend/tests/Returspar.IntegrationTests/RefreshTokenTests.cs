using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// US-4.2 Förbli inloggad (#35)
public class RefreshTokenTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Utgangen_access_token_kan_fornyas_utan_ny_inloggning()
    {
        var (accessToken, refreshToken) = await LogInAsync();

        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetMeAsync(accessToken)).StatusCode);

        var refresh = await RefreshAsync(refreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var pair = await refresh.Content.ReadFromJsonAsync<JsonElement>();
        var newRefreshToken = pair.GetProperty("refreshToken").GetString();
        Assert.NotEqual(refreshToken, newRefreshToken);
        var me = await GetMeAsync(pair.GetProperty("accessToken").GetString()!);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Anvand_refresh_token_nekas_och_hela_kedjan_aterkallas()
    {
        var (_, firstRefreshToken) = await LogInAsync();
        var first = await RefreshAsync(firstRefreshToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var secondRefreshToken = await ReadRefreshTokenAsync(first);

        var reuse = await RefreshAsync(firstRefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        // Den som stal den gamla token ska inte heller kunna fortsätta med den nya.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(secondRefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Samma_refresh_token_samtidigt_tva_ganger_raknas_som_ateranvandning()
    {
        // En tjuv som skickar den stulna token samtidigt som användaren ska inte få en egen giltig kedja.
        // Upprepas, eftersom två anrop inte alltid hamnar exakt samtidigt.
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var (_, refreshToken) = await LogInAsync();

            var responses = await Task.WhenAll(RefreshAsync(refreshToken), RefreshAsync(refreshToken));

            var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Unauthorized);
            // Återanvändningen återkallade hela kedjan, även vinnarens nya token.
            var next = await RefreshAsync(await ReadRefreshTokenAsync(winner));
            Assert.Equal(HttpStatusCode.Unauthorized, next.StatusCode);
        }
    }

    [Fact]
    public async Task Fornyelse_fungerar_efter_6_dagar_men_inte_8_dagar_efter_inloggning()
    {
        var (_, refreshToken) = await LogInAsync();

        factory.Clock.Advance(TimeSpan.FromDays(6));
        var afterSixDays = await RefreshAsync(refreshToken);
        Assert.Equal(HttpStatusCode.OK, afterSixDays.StatusCode);
        var newRefreshToken = await ReadRefreshTokenAsync(afterSixDays);

        // Kedjan räknas från inloggningen, inte från senaste förnyelsen.
        factory.Clock.Advance(TimeSpan.FromDays(2));
        var afterEightDays = await RefreshAsync(newRefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, afterEightDays.StatusCode);
    }

    [Fact]
    public async Task Okand_refresh_token_nekas()
    {
        var response = await RefreshAsync("finns-inte");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        // Svaret kommer från förnyelsen och inte från inloggningsskyddet, som också svarar 401.
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Logga in igen", problem.GetProperty("detail").GetString());
    }

    private async Task<(string AccessToken, string RefreshToken)> LogInAsync()
    {
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "kund@nordverk.example", password = PostgresApiFactory.SeedPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<JsonElement>();
        return (tokens.GetProperty("accessToken").GetString()!, tokens.GetProperty("refreshToken").GetString()!);
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

    private static async Task<string> ReadRefreshTokenAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()!;

    private Task<HttpResponseMessage> GetMeAsync(string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.GetAsync("/api/auth/me");
    }
}
