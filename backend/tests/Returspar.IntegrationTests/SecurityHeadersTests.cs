using System.Net;

namespace Returspar.IntegrationTests;

// #51 F1: säkerhetsheaders på alla svar från API:t (docs/06, Säkerhet), även på fel.
public class SecurityHeadersTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/api/orders", HttpStatusCode.Unauthorized)]
    // En okänd adress är också stängd för den som inte är inloggad (fallback-policyn).
    [InlineData("/finns-inte", HttpStatusCode.Unauthorized)]
    public async Task Svaret_har_sakerhetsheaders(string path, HttpStatusCode expected)
    {
        var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", Header(response, "Content-Security-Policy"));
        // #51 F3: avslöjar inte vilken webbserver som kör.
        Assert.Null(Header(response, "Server"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(",", values)
            : null;
}