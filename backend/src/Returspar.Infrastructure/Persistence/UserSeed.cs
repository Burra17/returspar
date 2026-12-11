using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Returspar.Domain.Customers;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;

namespace Returspar.Infrastructure.Persistence;

// Påhittade testkonton, ett eller två per roll, så att den som rättar kan logga in i den driftsatta appen.
// Körs vid varje start men skapar bara det som saknas. Lösenordet kommer från Seed:Password.
public static class UserSeed
{
    public const string Nordverk = "Nordverk AB";
    public const string Bergsbruket = "Bergsbruket AB";

    public const string NordverkCustomer = "kund@nordverk.example";
    public const string BergsbruketCustomer = "kund@bergsbruk.example";
    public const string Technician1 = "tekniker1@returspar.example";
    public const string Technician2 = "tekniker2@returspar.example";

    private static readonly (string Email, string Role, string? Customer)[] Accounts =
    [
        (NordverkCustomer, Roles.Customer, Nordverk),
        // En kollega på samma företag, som ser samma ordrar (US-1.2, svar 1).
        ("kund2@nordverk.example", Roles.Customer, Nordverk),
        (BergsbruketCustomer, Roles.Customer, Bergsbruket),
        (Technician1, Roles.Technician, null),
        (Technician2, Roles.Technician, null),
        ("chef@returspar.example", Roles.CenterManager, null),
    ];

    public static async Task SeedTestAccountsAsync(this IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(UserSeed));

        var password = configuration["Seed:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:Password saknas, inga testkonton skapas.");
            return;
        }

        var db = provider.GetRequiredService<RetursparDbContext>();
        var roles = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = provider.GetRequiredService<UserManager<AppUser>>();

        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole(role));
            }
        }

        foreach (var name in Accounts.Select(a => a.Customer).OfType<string>().Distinct())
        {
            if (!await db.Customers.AnyAsync(c => c.Name == name))
            {
                db.Customers.Add(new Customer { Name = name });
            }
        }
        await db.SaveChangesAsync();

        foreach (var (email, role, customerName) in Accounts)
        {
            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                var customerId = customerName is null
                    ? (int?)null
                    : (await db.Customers.SingleAsync(c => c.Name == customerName)).Id;
                user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, CustomerId = customerId };
                EnsureSucceeded(await users.CreateAsync(user, password), email);
            }

            // Kontrolleras även för konton som redan finns. Avbröts en tidigare start mellan konto och roll
            // rättas det här, i stället för att kontot står kvar utan roll och inte kan logga in.
            if (!await users.IsInRoleAsync(user, role))
            {
                EnsureSucceeded(await users.AddToRoleAsync(user, role), email);
            }
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string email)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Kunde inte skapa {email}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
        }
    }
}
