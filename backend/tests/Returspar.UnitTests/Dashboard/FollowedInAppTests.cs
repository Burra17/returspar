using Returspar.Application.Dashboard;

namespace Returspar.UnitTests.Dashboard;

// Mätvärde 2 (#50): andelen ordrar som följs i appen.
public class FollowedInAppTests
{
    [Fact]
    public void Sex_av_atta_ordrar_ar_75_procent()
    {
        Assert.Equal(75, FollowedInApp.Percent(6, 8));
    }

    [Fact]
    public void Tva_av_tre_avrundas_inte()
    {
        Assert.Equal(200.0 / 3, FollowedInApp.Percent(2, 3));
    }

    [Fact]
    public void Ingen_order_foljd_ar_noll_procent()
    {
        Assert.Equal(0, FollowedInApp.Percent(0, 3));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Farre_an_tre_ordrar_ger_for_lite_data(int followed, int orders)
    {
        Assert.Null(FollowedInApp.Percent(followed, orders));
    }
}