using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Returspar.Application.Auth;
using Returspar.Application.Bearings;
using Returspar.Application.Orders;
using Returspar.Application.Receiving;
using Returspar.Application.Dashboard;
using Returspar.Application.SavedSteel;
using Returspar.Application.Inspection;
using Returspar.Application.WorkQueue;
using Returspar.Infrastructure.Auth;
using Returspar.Infrastructure.Bearings;
using Returspar.Infrastructure.Orders;
using Returspar.Infrastructure.Receiving;
using Returspar.Infrastructure.Dashboard;
using Returspar.Infrastructure.SavedSteel;
using Returspar.Infrastructure.Inspection;
using Returspar.Infrastructure.WorkQueue;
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

        services.TryAddSingleton(TimeProvider.System);

        // Användare och roller i databasen, med hashade lösenord (PBKDF2).
        services
            .AddIdentityCore<AppUser>(options =>
            {
                // Längd slår teckenregler (OWASP, NIST 800-63B): en lång lösenfras är starkare än "Lösenord1!".
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;

                // MB-6: fem fel i rad låser kontot i 15 minuter, alltså högst 20 gissningar i timmen.
                // Priset: den som vet en e-postadress kan låsa kontot en stund (docs/sakerhet).
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<RetursparDbContext>();

        // Utan en riktig nyckel vägrar appen starta. Ett tydligt fel är bättre än en app utan skydd.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => Encoding.UTF8.GetByteCount(o.Key) >= JwtOptions.MinimumKeyBytes,
                $"Jwt:Key saknas eller är kortare än {JwtOptions.MinimumKeyBytes} byte.")
            .ValidateOnStart();

        services.AddSingleton<TokenIssuer>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<IAuthService, AuthService>();

        services.AddScoped<IValidator<CreateOrderRequest>, CreateOrderValidator>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IBearingTypeService, BearingTypeService>();

        services.AddScoped<IValidator<ReceiveOrderRequest>, ReceiveOrderValidator>();
        services.AddScoped<IReceivingService, ReceivingService>();
        services.AddScoped<IWorkQueueService, WorkQueueService>();
        services.AddScoped<IValidator<RecordDecisionRequest>, RecordDecisionValidator>();
        services.AddScoped<IValidator<MoveBearingRequest>, MoveBearingValidator>();
        services.AddScoped<IInspectionService, InspectionService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<ISavedSteelService, SavedSteelService>();

        return services;
    }

    public static void MigrateDatabase(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<RetursparDbContext>().Database.Migrate();
    }
}
