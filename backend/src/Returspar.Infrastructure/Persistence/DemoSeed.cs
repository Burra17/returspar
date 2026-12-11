using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Returspar.Domain.Bearings;
using Returspar.Domain.Orders;

namespace Returspar.Infrastructure.Persistence;

// Påhittade ordrar med lager i alla statusar (#49), så att den som rättar ser kön, översikten och tidslinjen
// med innehåll. Körs bara när Seed:DemoData är true, och bara en gång: ordrarna känns igen på kundreferensen.
// Allt går genom domänens metoder med tider bakåt, så historiken, ägaren och besluten blir som i appen.
public static class DemoSeed
{
    public const string ReferencePrefix = "DEMO-";

    // Demoordrarna känns igen på kundreferensen. Används även av testerna.
    public static IQueryable<ReturnOrder> DemoOrders(this RetursparDbContext db) =>
        db.ReturnOrders.Where(o => o.CustomerReference!.StartsWith(ReferencePrefix));

    private const int SmallType = 1; // 6205 Spårkullager
    private const string SmallSize = "25x52x15 mm";
    private const int LargeType = 2; // 6310 Spårkullager
    private const string LargeSize = "50x110x27 mm";

    public static async Task SeedDemoDataAsync(this IServiceProvider services, IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("Seed:DemoData"))
        {
            return;
        }

        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoSeed));

        // Demodatan är en bekvämlighet. Ett fel i den loggas, men får aldrig stoppa API:t i drift.
        try
        {
            await SeedAsync(provider, logger);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Demodatan kunde inte skapas. API:t startar ändå.");
        }
    }

    private static async Task SeedAsync(IServiceProvider provider, ILogger logger)
    {
        var db = provider.GetRequiredService<RetursparDbContext>();

        // Utan pågående anrop ser kontexten alla företag, så kontrollen gäller hela databasen.
        if (await db.DemoOrders().AnyAsync())
        {
            return;
        }

        string[] emails = [UserSeed.NordverkCustomer, UserSeed.BergsbruketCustomer, UserSeed.Technician1, UserSeed.Technician2];
        var accounts = await db.Users.Where(u => emails.Contains(u.Email!)).ToDictionaryAsync(u => u.Email!);
        if (emails.Any(email => !accounts.ContainsKey(email)))
        {
            logger.LogWarning("Testkontona saknas, så ingen demodata skapas. Sätt Seed:Password.");
            return;
        }

        var nordverk = accounts[UserSeed.NordverkCustomer];
        var bergsbruket = accounts[UserSeed.BergsbruketCustomer];
        var tech1 = accounts[UserSeed.Technician1].Id;
        var tech2 = accounts[UserSeed.Technician2].Id;
        var now = provider.GetRequiredService<TimeProvider>().GetUtcNow();
        DateTimeOffset DaysAgo(double days) => now.AddDays(-days);

        // 1. Skickad av kunden dagen före första starten: väntar på att paketet kommer fram.
        var registered = ReturnOrder.Create(nordverk.CustomerId!.Value, nordverk.Id, "Anna Andersson", "DEMO-1001",
            [Small("NV-D101"), Large("NV-D102")], DaysAgo(1));

        // 2. Mottagen för tio dagar sedan. Ett lager i varje steg, ett saknas och ett låg i paketet utan att stå
        // på ordern.
        var mixed = ReturnOrder.Create(nordverk.CustomerId.Value, nordverk.Id, "Anna Andersson", "DEMO-1002",
            [Small("NV-D201"), Small("NV-D202"), Large("NV-D203"), Large("NV-D204"), Small("NV-D205")], DaysAgo(12));
        var mixedBearings = mixed.Bearings.ToList();
        mixed.Receive(mixedBearings.Take(4).ToList(),
            [new UnexpectedBearing(SmallType, SmallSize, "NV-D206", "Låg överst i lådan utan följesedel.")],
            tech1, DaysAgo(10));

        // NV-D201 ligger kvar i kön. NV-D202 renoveras av tekniker1 just nu.
        var inProgress = mixedBearings[1];
        inProgress.Start(tech1, DaysAgo(9));
        inProgress.Decide(NewDecision(2, DecisionOutcome.Refurbish, [DamageType.Wear],
            "Lätt slitage på löpbanan. Lagret renoveras.", null), tech1, DaysAgo(8));
        inProgress.MoveTo(BearingStatus.InProgress, tech1, DaysAgo(7));

        // NV-D203 är inspekterat av tekniker2 och väntar på nästa steg.
        var inspected = mixedBearings[2];
        inspected.Start(tech2, DaysAgo(9));
        inspected.Decide(NewDecision(3, DecisionOutcome.Repair, [DamageType.Wear, DamageType.Corrosion],
            "Korrosion på ytterringen. Vi byter ytterringen och renoverar resten.",
            "Kontrollera tätningen extra, kunden har haft vatten i maskinen."), tech2, DaysAgo(6));

        // NV-D204 skrotas: intern kommentar finns men syns aldrig för kunden (MB-2).
        var scrapped = mixedBearings[3];
        scrapped.Start(tech1, DaysAgo(8));
        scrapped.Decide(NewDecision(4, DecisionOutcome.Scrap, [DamageType.Cracking, DamageType.Overheating],
            "Spricka i innerringen efter överhettning. Lagret går inte att renovera.",
            "Missfärgning tyder på smörjfel. Ta upp med kundens underhållsansvarige."), tech1, DaysAgo(5));
        scrapped.MoveTo(BearingStatus.Scrapped, tech1, DaysAgo(4));

        // 3. Äldre order där allt är klart: ger översikten fyra ledtider till beslut och till retur.
        var finished = ReturnOrder.Create(nordverk.CustomerId.Value, nordverk.Id, "Anna Andersson", "DEMO-1003",
            [Large("NV-D301"), Large("NV-D302"), Small("NV-D303"), Small("NV-D304")], DaysAgo(25));
        var received = DaysAgo(23);
        finished.Receive(finished.Bearings.ToList(), [], tech2, received);
        foreach (var (bearing, decidedAfter) in finished.Bearings.Zip(new[] { 1.0, 2, 4, 6 }))
        {
            ReturnRefurbished(bearing, tech2, received, decidedAfter, returnedAfter: decidedAfter + 3);
        }

        // 4. Bergsbrukets order, så att den kunden har något att se och MB-1 går att visa.
        var other = ReturnOrder.Create(bergsbruket.CustomerId!.Value, bergsbruket.Id, "Bertil Berg", "DEMO-2001",
            [Small("BB-D401"), Small("BB-D402"), Large("BB-D403")], DaysAgo(15));
        var otherReceived = DaysAgo(14);
        other.Receive(other.Bearings.ToList(), [], tech1, otherReceived);
        var otherBearings = other.Bearings.ToList();
        otherBearings[1].Start(tech1, DaysAgo(13));
        otherBearings[1].Decide(NewDecision(1, DecisionOutcome.Refurbish, [], "Lagret ser ut som nytt.", null),
            tech1, DaysAgo(11));
        ReturnRefurbished(otherBearings[2], tech1, otherReceived, decidedAfter: 2, returnedAfter: 6);

        db.ReturnOrders.AddRange(registered, mixed, finished, other);
        await db.SaveChangesAsync();
        logger.LogInformation("Demodata skapad: fyra ordrar med lager i alla statusar.");
    }

    private static NewBearing Small(string serial) => new(SmallType, SmallSize, serial);

    private static NewBearing Large(string serial) => new(LargeType, LargeSize, serial);

    private static NewDecision NewDecision(int damageClass, DecisionOutcome outcome, DamageType[] damageTypes,
        string customerComment, string? internalComment) =>
        new(damageClass, outcome, damageTypes, null, customerComment, internalComment);

    // Startas och beslutas efter decidedAfter dagar, renoveras och skickas tillbaka efter returnedAfter dagar.
    private static void ReturnRefurbished(
        Bearing bearing, string technicianId, DateTimeOffset received, double decidedAfter, double returnedAfter)
    {
        bearing.Start(technicianId, received.AddHours(2));
        bearing.Decide(NewDecision(1, DecisionOutcome.Refurbish, [], "Renoverat och kontrollerat.", null),
            technicianId, received.AddDays(decidedAfter));
        bearing.MoveTo(BearingStatus.InProgress, technicianId, received.AddDays(decidedAfter).AddHours(1));
        bearing.MoveTo(BearingStatus.ReturnedToCustomer, technicianId, received.AddDays(returnedAfter));
    }
}
