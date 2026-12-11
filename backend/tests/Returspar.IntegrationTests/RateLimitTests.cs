using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Returspar.IntegrationTests;

// MB-6 Gissa lösenord (#42). Anropen ser ut som på Render (#51): Cloudflare sätter True-Client-IP till
// användarens adress, och X-Forwarded-For slutar med Cloudflare och en av Renders interna lastbalanserare.
public class RateLimitTests(RateLimitApiFactory factory) : IClassFixture<RateLimitApiFactory>
{
    private const string Cloudflare = "104.22.219.122";

    [Fact]
    public async Task Sjatte_inloggningen_inom_en_minut_svarar_429_med_Retry_After()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await WrongLoginAsync("198.51.100.1")).StatusCode);
        }

        var sixth = await WrongLoginAsync("198.51.100.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.True(sixth.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        var problem = await sixth.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("För många försök. Vänta en minut och försök igen.", problem.GetProperty("detail").GetString());
    }

    // #51 F4: på Render gick varje försök genom en ny intern lastbalanserare, och taket slog aldrig till.
    [Fact]
    public async Task Taket_galler_aven_nar_anropen_gar_genom_olika_lastbalanserare()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await WrongLoginAsync("198.51.100.2", renderProxy: $"10.29.95.{attempt}");
        }

        var sixth = await WrongLoginAsync("198.51.100.2", renderProxy: "10.29.95.99");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    // #51 F4: alla som gick genom samma lastbalanserare delade tak, så en angripare kunde stänga ute andra.
    [Fact]
    public async Task Taket_galler_per_anvandarens_adress_och_inte_per_lastbalanserare()
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            await WrongLoginAsync("198.51.100.3");
        }

        var otherUser = await WrongLoginAsync("198.51.100.4");

        Assert.Equal(HttpStatusCode.Unauthorized, otherUser.StatusCode);
    }

    // Render rensar inte X-Forwarded-For, så en angripare kan lägga egna adresser först i den. De räknas inte.
    // True-Client-IP skrivs över av Cloudflare och går inte att skicka själv.
    [Fact]
    public async Task Adresser_som_klienten_sjalv_skickar_raknas_inte()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await WrongLoginAsync("198.51.100.5", spoofed: $"192.168.1.{attempt}");
        }

        var sixth = await WrongLoginAsync("198.51.100.5", spoofed: "192.168.1.99");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    [Fact]
    public async Task Fornyelse_har_ocksa_ett_tak()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await PostAsync("/api/auth/refresh", new { refreshToken = "finns-inte" }, "198.51.100.6", $"10.29.95.{attempt}", null)).StatusCode);
        }

        var sixth = await PostAsync("/api/auth/refresh", new { refreshToken = "finns-inte" }, "198.51.100.6", "10.29.95.99", null);

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    private Task<HttpResponseMessage> WrongLoginAsync(string clientIp, string renderProxy = "10.29.95.47", string? spoofed = null) =>
        PostAsync("/api/auth/login", new { email = "ingen@returspar.example", password = "fel-losenord-123" }, clientIp, renderProxy, spoofed);

    // Rubrikerna som Renders proxy skickar vidare till API:t, enligt diagnosloggen i #51.
    private Task<HttpResponseMessage> PostAsync(string path, object body, string clientIp, string renderProxy, string? spoofed)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        var forwardedFor = $"{clientIp}, {Cloudflare}, {renderProxy}";
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", spoofed is null ? forwardedFor : $"{spoofed}, {forwardedFor}");
        request.Headers.TryAddWithoutValidation("True-Client-IP", clientIp);
        return factory.CreateClient().SendAsync(request);
    }
}