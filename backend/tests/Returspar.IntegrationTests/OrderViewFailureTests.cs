using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// Mätvärde 2 får aldrig ta kundens vy med sig: går öppningen inte att spara ska ordern och lagret ändå visas.
public class OrderViewFailureTests(OrderViewFailureTests.BrokenOrderViewsApiFactory factory)
    : IClassFixture<OrderViewFailureTests.BrokenOrderViewsApiFactory>
{
    [Fact]
    public async Task Kunden_ser_ordern_och_lagret_fast_oppningen_inte_gar_att_spara()
    {
        var bearingId = (await factory.CreateAndReceiveAsync(["V1-1"]))["V1-1"];
        await using var db = DirectDb.Context(factory);
        var orderId = await db.Set<Domain.Bearings.Bearing>().Where(b => b.Id == bearingId)
            .Select(b => b.ReturnOrderId).SingleAsync();

        var customer = await factory.CreateLoggedInClientAsync(TestOrders.Customer);

        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync($"/api/orders/{orderId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync($"/api/orders/{orderId}/bearings/{bearingId}")).StatusCode);
        Assert.False(await db.OrderViews.AnyAsync(v => v.ReturnOrderId == orderId));
    }

    // API:t där varje försök att spara en öppning misslyckas, som när databasen inte svarar.
    public sealed class BrokenOrderViewsApiFactory : PostgresApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<RetursparDbContext>(options => options.AddInterceptors(new FailOrderViews())));
        }
    }

    private sealed class FailOrderViews : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<OrderView>().Any(e => e.State == EntityState.Added)
                ? throw new DbUpdateException("Öppningen gick inte att spara (test).")
                : ValueTask.FromResult(result);
    }
}