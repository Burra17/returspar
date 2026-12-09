using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Infrastructure.Persistence;

namespace Returspar.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Kommer från user-secrets lokalt, från .env i compose och från Renders miljövariabler i drift.
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default saknas.");

        // Retry tar hand om korta avbrott, till exempel när Neon vaknar efter att ha sovit.
        services.AddDbContext<RetursparDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure()));

        return services;
    }

    public static void MigrateDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<RetursparDbContext>().Database.Migrate();
    }
}
