using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// US-4.3 Logga ut (#36)
public class LogoutTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Efter_utloggning_fungerar_refresh_token_inte_langre()
    {
        var refreshToken = await LogInAsync();

        var logout = await LogOutAsync(refreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Utloggning_aterkallar_hela_kedjan()
    {
        // Utloggning med en äldre token i kedjan stänger även den senaste.
        var firstRefreshToken = await LogInAsync();
        var refresh = await RefreshAsync(firstRefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var latestRefreshToken = (await refresh.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("refreshToken").GetString()!;

        var logout = await LogOutAsync(firstRefreshToken);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(latestRefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Utloggning_med_okand_token_svarar_som_vanligt()
    {
        // Samma svar som vid en riktig utloggning, så att ingen kan pröva vilka tokens som finns.
        var logout = await LogOutAsync("finns-inte");

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    private async Task<string> LogInAsync()
    {
        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = "kund@nordverk.example", password = PostgresApiFactory.SeedPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()!;
    }

    private Task<HttpResponseMessage> LogOutAsync(string refreshToken) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/logout", new { refreshToken });

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new { refreshToken });
}
