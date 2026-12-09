namespace Returspar.IntegrationTests;

// Frontenden och API:t ligger på olika adresser i drift, så webbläsaren frågar först (preflight)
// om frontenden får anropa API:t. Bara frontendens egen adress ska få ja.
public class CorsTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Frontendens_adress_far_anropa_api()
    {
        var response = await SendPreflightFrom(PostgresApiFactory.FrontendOrigin);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed));
        Assert.Equal(PostgresApiFactory.FrontendOrigin, Assert.Single(allowed));
    }

    [Fact]
    public async Task Okand_adress_far_inte_anropa_api()
    {
        var response = await SendPreflightFrom("https://elak-sida.example");

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private async Task<HttpResponseMessage> SendPreflightFrom(string origin)
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/health");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        return await client.SendAsync(request);
    }
}
