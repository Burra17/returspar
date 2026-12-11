using Returspar.Application.SavedSteel;

namespace Returspar.UnitTests.SavedSteel;

// US-3.3 Materialbesparing (#32): 70 % av lagertypens vikt.
public class SavedSteelTests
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
    public void Tva_lager_om_10_kg_sparar_14_kg()
    {
        Assert.Equal(14.0m, SavedSteelRule.KgFor(10m) + SavedSteelRule.KgFor(10m));
    }
}