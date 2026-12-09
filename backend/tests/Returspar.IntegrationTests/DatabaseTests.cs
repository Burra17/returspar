using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

public class DatabaseTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Api_kor_alla_migreringar_nar_det_startar()
    {
        // CreateClient startar API:t, precis som när Render startar containern.
        factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync();
        var applied = await db.Database.GetAppliedMigrationsAsync();

        Assert.Empty(pending);
        Assert.NotEmpty(applied);
    }
}
