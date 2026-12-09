using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace Returspar.IntegrationTests;

// API:t som på Render: taket är 5 försök per minut, och IP-adressen kommer från X-Forwarded-For
// som proxyn lägger till. Varje test använder en egen adress, så att testerna inte delar på taket.
public sealed class RateLimitApiFactory : PostgresApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("RateLimit:PermitLimit", "5");
        builder.UseSetting("ForwardedHeaders:Enabled", "true");
    }
}

// MB-6 Gissa lösenord (#42)
public class RateLimitTests(RateLimitApiFactory factory) : IClassFixture<RateLimitApiFactory>
{
    [Fact]
    public async Task Sjatte_inloggningen_inom_en_minut_svarar_429_med_Retry_After()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await WrongLoginAsync("10.0.0.1")).StatusCode);
        }

        var sixth = await WrongLoginAsync("10.0.0.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.True(sixth.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        var problem = await sixth.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("För många försök. Vänta en minut och försök igen.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Taket_galler_per_ip_adress()
    {
        for (var attempt = 0; attempt < 6; attempt++)
        {
            await WrongLoginAsync("10.0.0.2");
        }

        // En annan användare bakom en annan adress ska inte drabbas.
        var otherAddress = await WrongLoginAsync("10.0.0.3");

        Assert.Equal(HttpStatusCode.Unauthorized, otherAddress.StatusCode);
    }

    [Fact]
    public async Task Adresser_som_klienten_sjalv_skickar_raknas_inte()
    {
        // En angripare som skickar en ny påhittad adress först i huvudet varje gång ska inte slippa taket.
        // Bara den sista adressen, den som proxyn lade till, räknas.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await WrongLoginAsync($"192.168.1.{attempt}, 10.0.0.4");
        }

        var sixth = await WrongLoginAsync("192.168.1.99, 10.0.0.4");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    [Fact]
    public async Task Fornyelse_har_ocksa_ett_tak()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync("10.0.0.5")).StatusCode);
        }

        var sixth = await RefreshAsync("10.0.0.5");

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
    }

    private Task<HttpResponseMessage> WrongLoginAsync(string forwardedFor) =>
        PostAsync("/api/auth/login", new { email = "kund@nordverk.example", password = "fel-losenord-123" }, forwardedFor);

    private Task<HttpResponseMessage> RefreshAsync(string forwardedFor) =>
        PostAsync("/api/auth/refresh", new { refreshToken = "finns-inte" }, forwardedFor);

    private Task<HttpResponseMessage> PostAsync(string path, object body, string forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        return factory.CreateClient().SendAsync(request);
    }
}
