using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;

namespace Returspar.UnitTests.Orders;

// US-2.1 Ta emot en order (#24): domänreglerna för mottagningen och lagrens historik.
public class ReceiveOrderTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Arrived = new(2026, 12, 12, 13, 5, 0, TimeSpan.Zero);
    private const string Technician = "tekniker-1";

    [Fact]
    public void Alla_avbockade_lager_far_status_mottagen_med_tidpunkt()
    {
        var order = OrderWithThreeBearings();

        order.Receive(order.Bearings, [], Technician, Arrived);

        Assert.All(order.Bearings, b =>
        {
            Assert.Equal(BearingStatus.Received, b.Status);
            Assert.Equal(Arrived, b.ReceivedAt);
        });
        Assert.Equal(Arrived, order.ReceivedAt);
        Assert.Equal(Technician, order.ReceivedById);
    }

    [Fact]
    public void Lager_som_inte_bockas_av_far_status_saknas()
    {
        var order = OrderWithThreeBearings();

        order.Receive([order.Bearings[0], order.Bearings[1]], [], Technician, Arrived);

        Assert.Equal(BearingStatus.Received, order.Bearings[0].Status);
        Assert.Equal(BearingStatus.Received, order.Bearings[1].Status);
        Assert.Equal(BearingStatus.Missing, order.Bearings[2].Status);
        Assert.Null(order.Bearings[2].ReceivedAt);
    }

    [Fact]
    public void Lager_som_inte_stod_pa_ordern_laggs_till_som_mottaget_med_kommentar()
    {
        var order = OrderWithThreeBearings();

        order.Receive(order.Bearings, [new UnexpectedBearing(2, "50x110x27 mm", "SN-EXTRA", "Låg överst i lådan")],
            Technician, Arrived);

        var extra = Assert.Single(order.Bearings, b => b.SerialNumber == "SN-EXTRA");
        Assert.Equal(BearingStatus.Received, extra.Status);
        Assert.Equal(Arrived, extra.ReceivedAt);
        Assert.Equal("Låg överst i lådan", extra.ReceiptComment);
        Assert.Equal(4, order.Bearings.Count);
    }

    [Fact]
    public void Bara_lager_som_inte_stod_pa_ordern_ar_inte_anmalda()
    {
        var order = OrderWithThreeBearings();

        order.Receive(order.Bearings, [new UnexpectedBearing(2, "50x110x27 mm", "SN-EXTRA", "Låg överst i lådan")],
            Technician, Arrived);

        Assert.Equal(["SN-EXTRA"], order.Bearings.Where(b => b.Unannounced).Select(b => b.SerialNumber));
    }

    [Fact]
    public void Lager_som_inte_stod_pa_ordern_kraver_kommentar()
    {
        var order = OrderWithThreeBearings();

        Assert.Throws<DomainRuleException>(() =>
            order.Receive(order.Bearings, [new UnexpectedBearing(2, "50x110x27 mm", "SN-EXTRA", " ")],
                Technician, Arrived));
    }

    [Fact]
    public void Lager_som_inte_stod_pa_ordern_far_inte_ha_ett_serienummer_som_redan_finns()
    {
        var order = OrderWithThreeBearings();

        Assert.Throws<DomainRuleException>(() =>
            order.Receive(order.Bearings, [new UnexpectedBearing(1, "25x52x15 mm", " sn-2 ", "Dubblett")],
                Technician, Arrived));
    }

    [Fact]
    public void Ett_lager_fran_en_annan_order_kan_inte_bockas_av()
    {
        var order = OrderWithThreeBearings();
        var other = OrderWithThreeBearings();

        Assert.Throws<DomainRuleException>(() =>
            order.Receive([other.Bearings[0]], [], Technician, Arrived));
    }

    [Fact]
    public void En_order_som_redan_ar_mottagen_kan_inte_tas_emot_igen_och_inget_andras()
    {
        var order = OrderWithThreeBearings();
        order.Receive([order.Bearings[0]], [], Technician, Arrived);

        Assert.Throws<InvalidStatusTransitionException>(() =>
            order.Receive(order.Bearings, [], "tekniker-2", Arrived.AddHours(1)));

        Assert.Equal(BearingStatus.Missing, order.Bearings[1].Status);
        Assert.Equal(Technician, order.ReceivedById);
        Assert.Equal(Arrived, order.ReceivedAt);
    }

    [Fact]
    public void Nya_lager_far_en_forsta_rad_i_historiken()
    {
        var order = OrderWithThreeBearings();

        var change = Assert.Single(order.Bearings[0].StatusChanges);
        Assert.Null(change.FromStatus);
        Assert.Equal(BearingStatus.Registered, change.ToStatus);
        Assert.Equal("kund-1", change.ChangedById);
        Assert.Equal(Created, change.ChangedAt);
    }

    [Fact]
    public void Mottagningen_sparar_varje_andring_i_historiken()
    {
        var order = OrderWithThreeBearings();

        order.Receive([order.Bearings[0]], [new UnexpectedBearing(2, "50x110x27 mm", "SN-EXTRA", "Extra")],
            Technician, Arrived);

        var received = order.Bearings[0].StatusChanges[^1];
        Assert.Equal(BearingStatus.Registered, received.FromStatus);
        Assert.Equal(BearingStatus.Received, received.ToStatus);
        Assert.Equal(Technician, received.ChangedById);
        Assert.Equal(Arrived, received.ChangedAt);

        var missing = order.Bearings[1].StatusChanges[^1];
        Assert.Equal(BearingStatus.Missing, missing.ToStatus);

        var extra = Assert.Single(order.Bearings.Single(b => b.SerialNumber == "SN-EXTRA").StatusChanges);
        Assert.Null(extra.FromStatus);
        Assert.Equal(BearingStatus.Received, extra.ToStatus);
    }

    private static ReturnOrder OrderWithThreeBearings() =>
        ReturnOrder.Create(7, "kund-1", "Anna Andersson", null,
            [
                new NewBearing(1, "25x52x15 mm", "SN-1"),
                new NewBearing(1, "25x52x15 mm", "SN-2"),
                new NewBearing(1, "25x52x15 mm", "SN-3"),
            ],
            Created);
}
