using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Returspar.Domain.Bearings;
using Returspar.Domain.Orders;
using Returspar.Infrastructure.Persistence;

namespace Returspar.IntegrationTests;

// US-3.3 Materialbesparing (#32). Varje test flyttar först klockan 400 dagar framåt, så att lagren från de
// andra testerna i klassen ligger utanför de senaste tolv månaderna.
public class SavedSteelTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private const string Technician = TestOrders.Technician;

    [Fact]
    public async Task Tva_renoverade_lager_om_10_kg_ger_14_kg_for_kunden_den_manaden()
    {
        factory.Clock.Advance(TimeSpan.FromDays(400));
        var typeId = await TypeWeighingAsync(10m);

        await ReturnAsync("S1-1", "Refurbish", typeId);
        await ReturnAsync("S1-2", "Refurbish", typeId);

        var row = Assert.Single(await SavedSteelAsync(TestOrders.Manager));
        Assert.Equal(UserSeed.Nordverk, row.GetProperty("customerName").GetString());
        Assert.Equal(factory.Clock.GetUtcNow().ToString("yyyy-MM"), row.GetProperty("month").GetString());
        Assert.Equal(14.0m, row.GetProperty("kg").GetDecimal());
    }

    [Fact]
    public async Task Reparerade_och_skrotade_lager_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(400));
        var typeId = await TypeWeighingAsync(10m);

        await ReturnAsync("S2-1", "Refurbish", typeId);
        await ReturnAsync("S2-2", "Repair", typeId);
        await ReturnAsync("S2-3", "Scrap", typeId);

        Assert.Equal(7.0m, Assert.Single(await SavedSteelAsync(TestOrders.Manager)).GetProperty("kg").GetDecimal());
    }

    // Ett beslut kan ändras först med US-2.3. Regeln gäller ändå redan nu: bara det gällande beslutet räknas.
    [Fact]
    public async Task Ett_beslut_som_andrats_fran_renovera_till_skrota_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(400));
        var typeId = await TypeWeighingAsync(10m);
        await ReturnAsync("S3-1", "Refurbish", typeId);
        var changed = await ReturnAsync("S3-2", "Refurbish", typeId);

        await ChangeDecisionToScrapAsync(changed);

        Assert.Equal(7.0m, Assert.Single(await SavedSteelAsync(TestOrders.Manager)).GetProperty("kg").GetDecimal());
    }

    [Fact]
    public async Task Kunden_ser_bara_sitt_eget_foretag_och_chefen_alla()
    {
        factory.Clock.Advance(TimeSpan.FromDays(400));
        var typeId = await TypeWeighingAsync(10m);
        await ReturnAsync("S4-1", "Refurbish", typeId);
        var other = await ReturnAsync("S4-2", "Refurbish", typeId);
        await MoveOrderToBergsbruketAsync(other);

        var nordverk = await SavedSteelAsync(TestOrders.Customer);
        var bergsbruket = await SavedSteelAsync(TestOrders.OtherCompany);
        var manager = await SavedSteelAsync(TestOrders.Manager);

        Assert.Equal(UserSeed.Nordverk, Assert.Single(nordverk).GetProperty("customerName").GetString());
        Assert.Equal(UserSeed.Bergsbruket, Assert.Single(bergsbruket).GetProperty("customerName").GetString());
        Assert.Equal([UserSeed.Bergsbruket, UserSeed.Nordverk],
            manager.Select(r => r.GetProperty("customerName").GetString()).Order());
    }

    [Fact]
    public async Task Lager_som_skickades_tillbaka_for_mer_an_tolv_manader_sedan_raknas_inte()
    {
        factory.Clock.Advance(TimeSpan.FromDays(400));
        var typeId = await TypeWeighingAsync(10m);
        await ReturnAsync("S5-1", "Refurbish", typeId);

        factory.Clock.Advance(TimeSpan.FromDays(370));

        Assert.Empty(await SavedSteelAsync(TestOrders.Manager));
    }

    // Centret ligger i Sverige: ett lager som skickas tillbaka 00:30 på nyårsdagen hör till januari, fast
    // klockan i UTC fortfarande är 23:30 den 31 december.
    [Fact]
    public async Task Manaden_raknas_i_svensk_tid()
    {
        var newYear = factory.Clock.GetUtcNow().Year + 2;
        factory.Clock.SetUtcNow(new DateTimeOffset(newYear - 1, 12, 31, 23, 30, 0, TimeSpan.Zero));
        var typeId = await TypeWeighingAsync(10m);

        await ReturnAsync("S6-1", "Refurbish", typeId);

        Assert.Equal($"{newYear}-01", Assert.Single(await SavedSteelAsync(TestOrders.Manager)).GetProperty("month").GetString());
    }

    [Fact]
    public async Task Tekniker_far_403()
    {
        var tech = await factory.CreateLoggedInClientAsync(Technician);

        Assert.Equal(HttpStatusCode.Forbidden, (await tech.GetAsync("/api/saved-steel")).StatusCode);
    }

    // En egen lagertyp med känd vikt, som kriteriets 10 kg.
    private async Task<int> TypeWeighingAsync(decimal weightKg)
    {
        await using var db = DirectDb.Context(factory);
        var type = new BearingType { Name = $"Testlager {Guid.NewGuid():N}", WeightKg = weightKg };
        db.BearingTypes.Add(type);
        await db.SaveChangesAsync();
        return type.Id;
    }

    // Lagret beslutas och avslutas som i appen: Renovera och Reparera skickas tillbaka, Skrota skrotas.
    private async Task<int> ReturnAsync(string serial, string outcome, int typeId)
    {
        var id = await factory.CreateDecidedBearingAsync(serial, outcome);
        await using (var db = DirectDb.Context(factory))
        {
            await db.Set<Bearing>().Where(b => b.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.BearingTypeId, typeId));
        }

        var tech = await factory.CreateLoggedInClientAsync(Technician);
        foreach (var status in outcome == "Scrap" ? ["Scrapped"] : new[] { "InProgress", "ReturnedToCustomer" })
        {
            Assert.Equal(HttpStatusCode.OK,
                (await tech.PostAsJsonAsync($"/api/bearings/{id}/status", new { status })).StatusCode);
        }

        return id;
    }

    // Som US-2.3 kommer att göra: den gamla raden blir inaktuell och en ny rad blir det gällande beslutet.
    private async Task ChangeDecisionToScrapAsync(int bearingId)
    {
        await using var db = DirectDb.Context(factory);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "Decision" SET "IsCurrent" = FALSE WHERE "BearingId" = {bearingId}""");
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "Decision" ("BearingId", "DamageClass", "Outcome", "DamageTypes", "DecidedById", "DecidedAt", "IsCurrent")
            SELECT "BearingId", 4, 'Scrap', ARRAY['Cracking'], "DecidedById", "DecidedAt", TRUE
            FROM "Decision" WHERE "BearingId" = {bearingId}
            """);
    }

    private async Task MoveOrderToBergsbruketAsync(int bearingId)
    {
        await using var db = DirectDb.Context(factory);
        var bergsbruket = await db.Customers.Where(c => c.Name == UserSeed.Bergsbruket).Select(c => c.Id).SingleAsync();
        var orderId = await db.Set<Bearing>().Where(b => b.Id == bearingId).Select(b => b.ReturnOrderId).SingleAsync();
        await db.Set<ReturnOrder>().Where(o => o.Id == orderId)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.CustomerId, bergsbruket));
    }

    private async Task<JsonElement[]> SavedSteelAsync(string email)
    {
        var client = await factory.CreateLoggedInClientAsync(email);
        var response = await client.GetAsync("/api/saved-steel");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray();
    }
}
