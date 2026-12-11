using Returspar.Domain.Bearings;

namespace Returspar.UnitTests.Bearings;

// US-3.3 Materialbesparing (#32): 70 % av lagertypens vikt, för renoverade lager som skickats tillbaka.
public class SavedSteelRuleTests
{
    [Fact]
    public void Ett_lager_som_vager_10_kg_sparar_7_kg()
    {
        Assert.Equal(7.0m, SavedSteelRule.KgFor(10m));
    }

    [Fact]
    public void Ett_latt_lager_raknas_utan_avrundning()
    {
        Assert.Equal(0.091m, SavedSteelRule.KgFor(0.13m));
    }

    [Fact]
    public void Ett_renoverat_lager_som_skickats_tillbaka_raknas()
    {
        Assert.True(SavedSteelRule.Counts(BearingStatus.ReturnedToCustomer, DecisionOutcome.Refurbish));
    }

    [Theory]
    [InlineData(DecisionOutcome.Repair)]
    [InlineData(DecisionOutcome.Scrap)]
    [InlineData(null)]
    public void Bara_beslutet_renovera_raknas(DecisionOutcome? outcome)
    {
        Assert.False(SavedSteelRule.Counts(BearingStatus.ReturnedToCustomer, outcome));
    }

    [Theory]
    [InlineData(BearingStatus.Inspected)]
    [InlineData(BearingStatus.InProgress)]
    [InlineData(BearingStatus.Scrapped)]
    public void Ett_renoverat_lager_raknas_forst_nar_det_skickats_tillbaka(BearingStatus status)
    {
        Assert.False(SavedSteelRule.Counts(status, DecisionOutcome.Refurbish));
    }
}