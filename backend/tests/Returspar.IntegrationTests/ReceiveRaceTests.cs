using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Returspar.Api.Auth;
using Returspar.Application.Receiving;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Persistence;
using Returspar.Infrastructure.Receiving;

namespace Returspar.IntegrationTests;

// US-2.1: två tekniker tar emot samma order samtidigt. Testerna i ReceiveOrderTests skickar två anrop på en
// gång, men de kan råka köras efter varandra. Här sparar en annan tekniker sin mottagning precis innan servicen
// sparar, efter att servicen redan har läst ordern. Då måste versionen (xmin) stoppa den andra.
public class ReceiveRaceTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 13, 5, 0, TimeSpan.Zero);

    [Fact]
    public async Task Den_som_sparar_sist_far_409_och_den_forstas_mottagning_galler()
    {
        var (orderId, firstTech, secondTech) = await CreateOrderAsync("SN-R1", "SN-R2");
        var service = ServiceWithCompetitor(orderId, secondTech, extraSerialNumber: null);
        var request = AllReceived(await BearingIdsAsync(orderId));

        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            service.ReceiveAsync(orderId, firstTech, request, default));

        var saved = await LoadOrderAsync(orderId);
        Assert.Equal(secondTech, saved.ReceivedById);
        Assert.All(saved.Bearings, b => Assert.Equal(2, b.StatusChanges.Count));
    }

    [Fact]
    public async Task Samma_extra_serienummer_fran_bada_ger_409_och_inte_serverfel()
    {
        var (orderId, firstTech, secondTech) = await CreateOrderAsync("SN-R10");
        var service = ServiceWithCompetitor(orderId, secondTech, extraSerialNumber: "SN-R11");
        var request = AllReceived(await BearingIdsAsync(orderId)) with
        {
            ExtraBearings = [new ExtraBearingRequest(1, "25x52x15 mm", "SN-R11", "Låg överst")],
        };

        await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            service.ReceiveAsync(orderId, firstTech, request, default));

        Assert.Equal(secondTech, (await LoadOrderAsync(orderId)).ReceivedById);
    }

    // En ReceivingService vars DbContext låter en annan tekniker ta emot ordern precis innan den sparar.
    private ReceivingService ServiceWithCompetitor(int orderId, string competitorId, string? extraSerialNumber)
    {
        var options = new DbContextOptionsBuilder<RetursparDbContext>(Options())
            .AddInterceptors(new CompetingReceiveInterceptor(() => ReceiveAsCompetitorAsync(orderId, competitorId, extraSerialNumber)))
            .Options;
        return new ReceivingService(NewContext(options), new ReceiveOrderValidator(), TimeProvider.System);
    }

    private async Task ReceiveAsCompetitorAsync(int orderId, string technicianId, string? extraSerialNumber)
    {
        await using var db = NewContext(Options());
        var order = await db.ReturnOrders.Include(o => o.Bearings).SingleAsync(o => o.Id == orderId);
        UnexpectedBearing[] extras = extraSerialNumber is null
            ? []
            : [new UnexpectedBearing(1, "25x52x15 mm", extraSerialNumber, "Låg överst")];
        order.Receive(order.Bearings, extras, technicianId, Now);
        await db.SaveChangesAsync();
    }

    private async Task<(int OrderId, string FirstTech, string SecondTech)> CreateOrderAsync(params string[] serials)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RetursparDbContext>();
        var customer = await db.Users.SingleAsync(u => u.Email == "kund@nordverk.example");
        var first = await db.Users.Where(u => u.Email == "tekniker1@returspar.example").Select(u => u.Id).SingleAsync();
        var second = await db.Users.Where(u => u.Email == "tekniker2@returspar.example").Select(u => u.Id).SingleAsync();
        var order = ReturnOrder.Create(customer.CustomerId!.Value, customer.Id, "Anna Andersson", null,
            serials.Select(s => new NewBearing(1, "25x52x15 mm", s)).ToList(), Now.AddDays(-2));
        db.ReturnOrders.Add(order);
        await db.SaveChangesAsync();
        return (order.Id, first, second);
    }

    private static ReceiveOrderRequest AllReceived(IReadOnlyList<int> bearingIds) => new(bearingIds, []);

    private async Task<List<int>> BearingIdsAsync(int orderId)
    {
        await using var db = NewContext(Options());
        return await db.ReturnOrders.Where(o => o.Id == orderId).SelectMany(o => o.Bearings).Select(b => b.Id).ToListAsync();
    }

    private async Task<ReturnOrder> LoadOrderAsync(int orderId)
    {
        await using var db = NewContext(Options());
        return await db.ReturnOrders.AsNoTracking().Include(o => o.Bearings).ThenInclude(b => b.StatusChanges)
            .SingleAsync(o => o.Id == orderId);
    }

    // Samma databas och inställningar som API:t, men utan DI, så att testet kan lägga till sin interceptor.
    private DbContextOptions<RetursparDbContext> Options() =>
        new DbContextOptionsBuilder<RetursparDbContext>()
            .UseNpgsql(factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Default"),
                npgsql => npgsql.EnableRetryOnFailure())
            .Options;

    // Utan pågående anrop ser HttpCurrentUser alla företag, som seedern och testerna.
    private static RetursparDbContext NewContext(DbContextOptions<RetursparDbContext> options) =>
        new(options, new HttpCurrentUser(new HttpContextAccessor()));

    // Kör den andra teknikerns mottagning en gång, precis innan den första sparar.
    private sealed class CompetingReceiveInterceptor(Func<Task> competitor) : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await competitor();
            }

            return result;
        }
    }
}
