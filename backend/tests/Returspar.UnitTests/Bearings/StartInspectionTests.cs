using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;

namespace Returspar.UnitTests.Bearings;

// US-2.4 Arbetskö (#27): Starta gör teknikern till ägare av ett mottaget lager.
public class StartInspectionTests
{
    private static readonly DateTimeOffset Arrived = new(2026, 12, 12, 13, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Started = Arrived.AddHours(2);

    [Fact]
    public void Mottaget_lager_far_agare_och_starttid_men_samma_status()
    {
        var bearing = ReceivedBearing();
        var changesBefore = bearing.StatusChanges.Count;

        bearing.Start("tekniker-1", Started);

        Assert.Equal("tekniker-1", bearing.OwnerId);
        Assert.Equal(Started, bearing.StartedAt);
        Assert.Equal(BearingStatus.Received, bearing.Status);
        Assert.Equal(changesBefore, bearing.StatusChanges.Count);
    }

    [Fact]
    public void Samma_tekniker_kan_starta_igen_och_starttiden_andras_inte()
    {
        var bearing = ReceivedBearing();
        bearing.Start("tekniker-1", Started);

        bearing.Start("tekniker-1", Started.AddHours(1));

        Assert.Equal(Started, bearing.StartedAt);
    }

    [Fact]
    public void Lager_som_en_kollega_ager_kan_inte_startas()
    {
        var bearing = ReceivedBearing();
        bearing.Start("tekniker-2", Started);

        Assert.Throws<NotOwnerException>(() => bearing.Start("tekniker-1", Started.AddHours(1)));

        Assert.Equal("tekniker-2", bearing.OwnerId);
        Assert.Equal(Started, bearing.StartedAt);
    }

    [Fact]
    public void Lager_som_inte_ar_mottaget_kan_inte_startas()
    {
        var order = OrderWithTwoBearings();
        order.Receive([order.Bearings[0]], [], "tekniker-1", Arrived);
        var registered = OrderWithTwoBearings().Bearings[0];
        var missing = order.Bearings[1];

        Assert.Throws<InvalidStatusTransitionException>(() => registered.Start("tekniker-1", Started));
        Assert.Throws<InvalidStatusTransitionException>(() => missing.Start("tekniker-1", Started));
        Assert.Null(missing.OwnerId);
    }

    private static Bearing ReceivedBearing()
    {
        var order = OrderWithTwoBearings();
        order.Receive(order.Bearings, [], "tekniker-1", Arrived);
        return order.Bearings[0];
    }

    private static ReturnOrder OrderWithTwoBearings() =>
        ReturnOrder.Create(7, "kund-1", "Anna Andersson", null,
            [new NewBearing(1, "25x52x15 mm", "SN-1"), new NewBearing(1, "25x52x15 mm", "SN-2")],
            Arrived.AddDays(-2));
}
