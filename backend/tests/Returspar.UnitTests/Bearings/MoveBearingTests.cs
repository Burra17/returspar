using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;

namespace Returspar.UnitTests.Bearings;

// US-2.6 Flytta lagret genom stegen (#29): statusflödet efter beslutet i docs/06.
public class MoveBearingTests
{
    private const string Owner = "tekniker-1";
    private static readonly DateTimeOffset Arrived = new(2026, 12, 12, 13, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Decided = Arrived.AddHours(3);
    private static readonly DateTimeOffset Moved = Decided.AddDays(1);

    [Theory]
    [InlineData(DecisionOutcome.Refurbish)]
    [InlineData(DecisionOutcome.Repair)]
    public void Renovera_eller_Reparera_kan_starta_arbete_med_tidpunkt(DecisionOutcome outcome)
    {
        var bearing = DecidedBearing(outcome);

        bearing.MoveTo(BearingStatus.InProgress, Owner, Moved);

        Assert.Equal(BearingStatus.InProgress, bearing.Status);
        var change = bearing.StatusChanges[^1];
        Assert.Equal((BearingStatus.Inspected, BearingStatus.InProgress, Owner, Moved),
            (change.FromStatus!.Value, change.ToStatus, change.ChangedById, change.ChangedAt));
    }

    [Fact]
    public void Under_arbete_kan_skickas_tillbaka_med_tidpunkt()
    {
        var bearing = DecidedBearing(DecisionOutcome.Refurbish);
        bearing.MoveTo(BearingStatus.InProgress, Owner, Moved);

        bearing.MoveTo(BearingStatus.ReturnedToCustomer, Owner, Moved.AddDays(2));

        Assert.Equal(BearingStatus.ReturnedToCustomer, bearing.Status);
        Assert.Equal(Moved.AddDays(2), bearing.StatusChanges[^1].ChangedAt);
    }

    [Fact]
    public void Skrota_gar_direkt_till_skrotad_utan_under_arbete()
    {
        var bearing = DecidedBearing(DecisionOutcome.Scrap);

        bearing.MoveTo(BearingStatus.Scrapped, Owner, Moved);

        Assert.Equal(
            [BearingStatus.Registered, BearingStatus.Received, BearingStatus.Inspected, BearingStatus.Scrapped],
            bearing.StatusChanges.Select(c => c.ToStatus));
    }

    [Theory]
    [InlineData(DecisionOutcome.Refurbish, BearingStatus.Scrapped)]
    [InlineData(DecisionOutcome.Repair, BearingStatus.ReturnedToCustomer)]
    [InlineData(DecisionOutcome.Scrap, BearingStatus.InProgress)]
    [InlineData(DecisionOutcome.Scrap, BearingStatus.ReturnedToCustomer)]
    [InlineData(DecisionOutcome.Refurbish, BearingStatus.Received)]
    [InlineData(DecisionOutcome.Refurbish, BearingStatus.Inspected)]
    public void Steg_som_inte_foljer_beslutet_nekas_och_inget_andras(DecisionOutcome outcome, BearingStatus next)
    {
        var bearing = DecidedBearing(outcome);
        var changesBefore = bearing.StatusChanges.Count;

        Assert.Throws<InvalidStatusTransitionException>(() => bearing.MoveTo(next, Owner, Moved));

        Assert.Equal(BearingStatus.Inspected, bearing.Status);
        Assert.Equal(changesBefore, bearing.StatusChanges.Count);
    }

    [Fact]
    public void Mottaget_lager_kan_inte_skickas_tillbaka_direkt()
    {
        var bearing = StartedBearing();

        Assert.Throws<InvalidStatusTransitionException>(() =>
            bearing.MoveTo(BearingStatus.ReturnedToCustomer, Owner, Moved));

        Assert.Equal(BearingStatus.Received, bearing.Status);
    }

    [Fact]
    public void Under_arbete_kan_inte_skrotas_forran_beslutet_kan_andras()
    {
        var bearing = DecidedBearing(DecisionOutcome.Refurbish);
        bearing.MoveTo(BearingStatus.InProgress, Owner, Moved);

        Assert.Throws<InvalidStatusTransitionException>(() => bearing.MoveTo(BearingStatus.Scrapped, Owner, Moved));
    }

    [Theory]
    [InlineData(BearingStatus.InProgress)]
    [InlineData(BearingStatus.ReturnedToCustomer)]
    [InlineData(BearingStatus.Scrapped)]
    public void Ett_avslutat_lager_kan_inte_flyttas(BearingStatus next)
    {
        var bearing = DecidedBearing(DecisionOutcome.Refurbish);
        bearing.MoveTo(BearingStatus.InProgress, Owner, Moved);
        bearing.MoveTo(BearingStatus.ReturnedToCustomer, Owner, Moved);

        Assert.Throws<InvalidStatusTransitionException>(() => bearing.MoveTo(next, Owner, Moved.AddHours(1)));
    }

    [Fact]
    public void En_kollegas_lager_nekas_och_inget_andras()
    {
        var bearing = DecidedBearing(DecisionOutcome.Refurbish);

        Assert.Throws<NotOwnerException>(() => bearing.MoveTo(BearingStatus.InProgress, "tekniker-2", Moved));

        Assert.Equal(BearingStatus.Inspected, bearing.Status);
    }

    private static Bearing DecidedBearing(DecisionOutcome outcome)
    {
        var bearing = StartedBearing();
        var (damageClass, damageTypes) = outcome switch
        {
            DecisionOutcome.Refurbish => (1, Array.Empty<DamageType>()),
            DecisionOutcome.Repair => (3, [DamageType.Wear]),
            _ => (4, [DamageType.Cracking]),
        };
        bearing.Decide(new NewDecision(damageClass, outcome, damageTypes, null, null, null), Owner, Decided);
        return bearing;
    }

    private static Bearing StartedBearing()
    {
        var order = ReturnOrder.Create(7, "kund-1", "Anna Andersson", null,
            [new NewBearing(1, "25x52x15 mm", "SN-1")], Arrived.AddDays(-2));
        order.Receive(order.Bearings, [], Owner, Arrived);
        var bearing = order.Bearings[0];
        bearing.Start(Owner, Arrived.AddHours(1));
        return bearing;
    }
}
