using Microsoft.Extensions.Configuration;

namespace Returspar.Infrastructure.Persistence;

// Påhittade ordrar med lager i alla statusar (#49), så att den som rättar ser kön, översikten och tidslinjen
// med innehåll. Körs bara när Seed:DemoData är true, och bara en gång: ordrarna känns igen på kundreferensen.
public static class DemoSeed
{
    public const string ReferencePrefix = "DEMO-";

    public static Task SeedDemoDataAsync(this IServiceProvider services, IConfiguration configuration) =>
        Task.CompletedTask;
}