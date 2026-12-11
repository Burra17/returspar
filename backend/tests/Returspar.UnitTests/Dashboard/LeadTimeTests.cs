using Returspar.Application.Dashboard;

namespace Returspar.UnitTests.Dashboard;

// US-3.1 Medianledtid (#30): regeln för medianen.
public class LeadTimeTests
{
    private static TimeSpan[] Days(params double[] days) => days.Select(TimeSpan.FromDays).ToArray();

    [Fact]
    public void Fem_lager_efter_1_2_3_4_och_9_dagar_ger_medianen_3()
    {
        Assert.Equal(3, LeadTime.MedianDays(Days(1, 2, 3, 4, 9)));
    }

    [Fact]
    public void Ordningen_spelar_ingen_roll()
    {
        Assert.Equal(3, LeadTime.MedianDays(Days(9, 1, 4, 3, 2)));
    }

    [Fact]
    public void Jamnt_antal_ger_medelvardet_av_de_tva_mittersta()
    {
        Assert.Equal(3.5, LeadTime.MedianDays(Days(1, 3, 4, 10)));
    }

    [Fact]
    public void Delar_av_dygn_raknas_med()
    {
        Assert.Equal(1.5, LeadTime.MedianDays([TimeSpan.FromHours(12), TimeSpan.FromHours(36), TimeSpan.FromDays(5)]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Farre_an_tre_lager_ger_ingen_median(int count)
    {
        Assert.Null(LeadTime.MedianDays(Days(Enumerable.Repeat(2.0, count).ToArray())));
    }

    [Fact]
    public void Tre_lager_racker()
    {
        Assert.Equal(2, LeadTime.MedianDays(Days(1, 2, 3)));
    }
}