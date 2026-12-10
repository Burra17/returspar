using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Api.Auth;
using Returspar.Domain.Customers;
using Returspar.Domain.Orders;
using Returspar.Domain.Users;
using Returspar.Infrastructure.Auth;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// Filtret som håller företagen isär (US-1.2, MB-1). Det ska neka som standard: bara kunder med ett företag
// och personal ser något, och den som inte passar in ser ingenting.
public class CustomerFilterTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    [Fact]
    public async Task Kund_ser_bara_sitt_eget_foretags_ordrar()
    {
        var (a, b) = await CreateTwoCompaniesWithOrdersAsync();

        var visible = await VisibleCustomerIdsAsync(Principal(Roles.Customer, customerId: a));

        Assert.Contains(a, visible);
        Assert.DoesNotContain(b, visible);
    }

    [Theory]
    [InlineData(Roles.Technician)]
    [InlineData(Roles.CenterManager)]
    public async Task Personal_ser_alla_foretags_ordrar(string role)
    {
        var (a, b) = await CreateTwoCompaniesWithOrdersAsync();

        var visible = await VisibleCustomerIdsAsync(Principal(role));

        Assert.Contains(a, visible);
        Assert.Contains(b, visible);
    }

    [Fact]
    public async Task Inloggad_utan_roll_ser_ingenting()
    {
        await CreateTwoCompaniesWithOrdersAsync();

        Assert.Empty(await VisibleCustomerIdsAsync(Principal(role: null)));
    }

    [Fact]
    public async Task Anrop_utan_inloggning_ser_ingenting()
    {
        await CreateTwoCompaniesWithOrdersAsync();

        Assert.Empty(await VisibleCustomerIdsAsync(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public async Task Kund_utan_foretag_i_token_ser_ingenting()
    {
        await CreateTwoCompaniesWithOrdersAsync();

        Assert.Empty(await VisibleCustomerIdsAsync(Principal(Roles.Customer, customerId: null)));
    }

    [Fact]
    public async Task Kundkonto_utan_foretag_far_en_tom_orderlista()
    {
        await CreateTwoCompaniesWithOrdersAsync();
        await CreateUserAsync("kund-utan-foretag@example.test", Roles.Customer, customerId: null);
        var client = await factory.CreateLoggedInClientAsync("kund-utan-foretag@example.test");

        var response = await client.GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
    }

    // Vilka företags ordrar en DbContext ser, med HttpCurrentUser för en viss användare i anropet.
    private async Task<List<int>> VisibleCustomerIdsAsync(ClaimsPrincipal user)
    {
        using var scope = factory.Services.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<RetursparDbContext>>();
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } };
        await using var db = new RetursparDbContext(options, new HttpCurrentUser(accessor));
        return await db.ReturnOrders.Select(o => o.CustomerId).Distinct().ToListAsync();
    }

    private static ClaimsPrincipal Principal(string? role, int? customerId = null)
    {
        List<Claim> claims = [new(ClaimNames.UserId, "user-1")];
        if (role is not null) claims.Add(new Claim(ClaimNames.Role, role));
        if (customerId is not null) claims.Add(new Claim(ClaimNames.CustomerId, customerId.Value.ToString()));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer", ClaimNames.UserId, ClaimNames.Role));
    }

    // Två nya företag med en order var, sparade utan filter (inget anrop pågår i testets scope).
    private async Task<(int A, int B)> CreateTwoCompaniesWithOrdersAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        var a = new Customer { Name = $"Företag A {Guid.NewGuid():N}" };
        var b = new Customer { Name = $"Företag B {Guid.NewGuid():N}" };
        db.Customers.AddRange(a, b);
        await db.SaveChangesAsync();

        var creator = await db.Users.Select(u => u.Id).FirstAsync();
        foreach (var company in new[] { a, b })
        {
            db.ReturnOrders.Add(ReturnOrder.Create(company.Id, creator, "Anna Andersson", null,
                [new NewBearing(1, "25x52x15 mm", "SN-1")], DateTimeOffset.UtcNow));
        }

        await db.SaveChangesAsync();
        return (a.Id, b.Id);
    }

    private async Task CreateUserAsync(string email, string role, int? customerId)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, CustomerId = customerId };
        Assert.True((await users.CreateAsync(user, PostgresApiFactory.SeedPassword)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
    }
}
