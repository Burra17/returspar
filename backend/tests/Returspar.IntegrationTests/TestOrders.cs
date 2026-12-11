using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Returspar.IntegrationTests;

// Lager i rätt läge för testerna av teknikerns arbete, skapade genom API:t som i appen.
internal static class TestOrders
{
    public const string Customer = "kund@nordverk.example";
    public const string OtherCompany = "kund@bergsbruk.example";
    public const string Technician = "tekniker1@returspar.example";
    public const string Colleague = "tekniker2@returspar.example";
    public const string Manager = "chef@returspar.example";

    // Kunden skickar en order och teknikern tar emot de angivna lagren (alla om inget anges), plus lager i
    // paketet som inte stod på ordern. Svarar med lagrens id per serienummer.
    public static async Task<Dictionary<string, int>> CreateAndReceiveAsync(
        this PostgresApiFactory factory, string[] serials, string[]? receivedSerials = null,
        string[]? unannouncedSerials = null)
    {
        var customer = await factory.CreateLoggedInClientAsync(Customer);
        var created = await customer.PostAsJsonAsync("/api/orders", new
        {
            contactPerson = "Anna Andersson",
            bearings = serials.Select(s => new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = s }),
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orderNumber = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderNumber").GetString();

        var tech = await factory.CreateLoggedInClientAsync(Technician);
        var order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        var ids = order.GetProperty("bearings").EnumerateArray()
            .ToDictionary(b => b.GetProperty("serialNumber").GetString()!, b => b.GetProperty("id").GetInt32());
        var received = (receivedSerials ?? serials).Select(s => ids[s]).ToArray();
        var response = await tech.PostAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/receive",
            new
            {
                receivedBearingIds = received,
                extraBearings = (unannouncedSerials ?? []).Select(s =>
                    new { bearingTypeId = 1, size = "25x52x15 mm", serialNumber = s, comment = "Låg överst" }),
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        if (unannouncedSerials is null)
        {
            return ids;
        }

        order = await tech.GetFromJsonAsync<JsonElement>($"/api/orders/by-number/{orderNumber}");
        return order.GetProperty("bearings").EnumerateArray()
            .ToDictionary(b => b.GetProperty("serialNumber").GetString()!, b => b.GetProperty("id").GetInt32());
    }

    // Ett mottaget lager som teknikern med den e-posten har startat. Svarar med lagrets id.
    public static async Task<int> CreateStartedBearingAsync(
        this PostgresApiFactory factory, string serial, string startedBy = Technician)
    {
        var id = (await factory.CreateAndReceiveAsync([serial]))[serial];
        var tech = await factory.CreateLoggedInClientAsync(startedBy);
        Assert.Equal(HttpStatusCode.OK, (await tech.PostAsync($"/api/bearings/{id}/start", null)).StatusCode);
        return id;
    }

    // Ett inspekterat lager med beslutet som teknikern med den e-posten har fattat. Svarar med lagrets id.
    public static async Task<int> CreateDecidedBearingAsync(
        this PostgresApiFactory factory, string serial, string outcome = "Refurbish", string decidedBy = Technician)
    {
        var id = await factory.CreateStartedBearingAsync(serial, decidedBy);
        object decision = outcome switch
        {
            "Refurbish" => new { damageClass = 1, outcome },
            "Repair" => new { damageClass = 3, outcome, damageTypes = new[] { "Wear" } },
            _ => new { damageClass = 4, outcome, damageTypes = new[] { "Cracking" } },
        };
        var tech = await factory.CreateLoggedInClientAsync(decidedBy);
        Assert.Equal(HttpStatusCode.Created,
            (await tech.PostAsJsonAsync($"/api/bearings/{id}/decisions", decision)).StatusCode);
        return id;
    }

    public static async Task<string> UserIdAsync(this PostgresApiFactory factory, string email)
    {
        await using var db = DirectDb.Context(factory);
        return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }
}
