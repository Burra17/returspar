using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;

namespace Returspar.UnitTests.Bearings;

// US-2.2 Registrera beslut (#25) och MB-3: domänreglerna för beslutet i docs/06.
public class RecordDecisionTests
{
    private const string Owner = "tekniker-1";
    private static readonly DateTimeOffset Arrived = new(2026, 12, 12, 13, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Decided = Arrived.AddHours(3);

    [Theory]
    [InlineData(1, DecisionOutcome.Refurbish)]
    [InlineData(2, DecisionOutcome.Refurbish)]
    [InlineData(3, DecisionOutcome.Repair)]
    [InlineData(4, DecisionOutcome.Scrap)]
    public void Skadeklassen_foreslar_beslutet(int damageClass, DecisionOutcome expected)
    {
        Assert.Equal(expected, Decision.SuggestedOutcome(damageClass));
    }

    [Fact]
    public void Skadeklass_2_med_foreslaget_beslut_ger_status_inspekterad_med_tidpunkt()
    {
        var bearing = StartedBearing();

        bearing.Decide(Refurbish(damageClass: 2), Owner, Decided);

        Assert.Equal(BearingStatus.Inspected, bearing.Status);
        var change = bearing.StatusChanges[^1];
        Assert.Equal((BearingStatus.Received, BearingStatus.Inspected, Owner, Decided),
            (change.FromStatus!.Value, change.ToStatus, change.ChangedById, change.ChangedAt));
        var decision = Assert.Single(bearing.Decisions);
        Assert.Same(decision, bearing.CurrentDecision);
        Assert.Equal((2, DecisionOutcome.Refurbish, Owner, Decided),
            (decision.DamageClass, decision.Outcome, decision.DecidedById, decision.DecidedAt));
    }

    [Fact]
    public void Avvikelse_utan_motivering_nekas_och_inget_sparas()
    {
        var bearing = StartedBearing();

        var error = Assert.Throws<DomainRuleException>(() =>
            bearing.Decide(Refurbish(damageClass: 4, deviationReason: "  "), Owner, Decided));

        Assert.Equal("Skriv varför du avviker.", error.Message);
        Assert.Equal(BearingStatus.Received, bearing.Status);
        Assert.Empty(bearing.Decisions);
    }

    [Fact]
    public void Avvikelse_med_motivering_sparas()
    {
        var bearing = StartedBearing();

        bearing.Decide(Refurbish(damageClass: 4, deviationReason: " Bara ytrost, kunden vill renovera. "), Owner, Decided);

        Assert.Equal("Bara ytrost, kunden vill renovera.", bearing.CurrentDecision!.DeviationReason);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Skadeklass_utanfor_1_till_4_nekas(int damageClass)
    {
        var bearing = StartedBearing();

        var error = Assert.Throws<DomainRuleException>(() =>
            bearing.Decide(Refurbish(damageClass), Owner, Decided));

        Assert.Equal("Välj skadeklass.", error.Message);
        Assert.Empty(bearing.Decisions);
    }

    [Theory]
    [InlineData(DecisionOutcome.Scrap, 4)]
    [InlineData(DecisionOutcome.Repair, 3)]
    public void Skrota_eller_Reparera_utan_skadetyp_nekas(DecisionOutcome outcome, int damageClass)
    {
        var bearing = StartedBearing();

        var error = Assert.Throws<DomainRuleException>(() =>
            bearing.Decide(new NewDecision(damageClass, outcome, [], null, null, null), Owner, Decided));

        Assert.Equal("Välj minst en skadetyp.", error.Message);
        Assert.Empty(bearing.Decisions);
    }

    [Fact]
    public void Skadetyper_och_bada_kommentarerna_sparas_och_samma_typ_bara_en_gang()
    {
        var bearing = StartedBearing();

        bearing.Decide(new NewDecision(4, DecisionOutcome.Scrap,
            [DamageType.Cracking, DamageType.Corrosion, DamageType.Cracking], null,
            " Sprickor i ytterringen. ", " Kolla leverantörens härdning. "), Owner, Decided);

        var decision = bearing.CurrentDecision!;
        Assert.Equal([DamageType.Cracking, DamageType.Corrosion], decision.DamageTypes);
        Assert.Equal("Sprickor i ytterringen.", decision.CustomerComment);
        Assert.Equal("Kolla leverantörens härdning.", decision.InternalComment);
    }

    [Fact]
    public void Tomma_kommentarer_sparas_som_null()
    {
        var bearing = StartedBearing();

        bearing.Decide(new NewDecision(1, DecisionOutcome.Refurbish, [], null, "  ", ""), Owner, Decided);

        Assert.Null(bearing.CurrentDecision!.CustomerComment);
        Assert.Null(bearing.CurrentDecision.InternalComment);
    }

    [Fact]
    public void En_kollegas_lager_nekas_och_beslutet_ar_oforandrat()
    {
        var bearing = StartedBearing(owner: "tekniker-2");

        Assert.Throws<NotOwnerException>(() => bearing.Decide(Refurbish(damageClass: 1), Owner, Decided));

        Assert.Equal(BearingStatus.Received, bearing.Status);
        Assert.Empty(bearing.Decisions);
    }

    [Fact]
    public void En_kollegas_lager_med_beslut_nekas_som_inte_agare()
    {
        var bearing = StartedBearing(owner: "tekniker-2");
        bearing.Decide(Refurbish(damageClass: 1), "tekniker-2", Decided);

        Assert.Throws<NotOwnerException>(() => bearing.Decide(Refurbish(damageClass: 2), Owner, Decided.AddHours(1)));

        Assert.Single(bearing.Decisions);
    }

    [Fact]
    public void Ett_lager_som_ingen_har_startat_nekas()
    {
        var bearing = ReceivedBearing();

        Assert.Throws<NotOwnerException>(() => bearing.Decide(Refurbish(damageClass: 1), Owner, Decided));
    }

    [Fact]
    public void Ett_andra_beslut_nekas_tills_beslut_kan_andras()
    {
        var bearing = StartedBearing();
        bearing.Decide(Refurbish(damageClass: 1), Owner, Decided);

        Assert.Throws<InvalidStatusTransitionException>(() =>
            bearing.Decide(Refurbish(damageClass: 2), Owner, Decided.AddHours(1)));

        Assert.Single(bearing.Decisions);
    }

    private static NewDecision Refurbish(int damageClass, string? deviationReason = null) =>
        new(damageClass, DecisionOutcome.Refurbish, [], deviationReason, null, null);

    private static Bearing StartedBearing(string owner = Owner)
    {
        var bearing = ReceivedBearing();
        bearing.Start(owner, Arrived.AddHours(1));
        return bearing;
    }

    private static Bearing ReceivedBearing()
    {
        var order = ReturnOrder.Create(7, "kund-1", "Anna Andersson", null,
            [new NewBearing(1, "25x52x15 mm", "SN-1")], Arrived.AddDays(-2));
        order.Receive(order.Bearings, [], Owner, Arrived);
        return order.Bearings[0];
    }
}
