using Returspar.Domain.Bearings;
using Returspar.Domain.Common;
using Returspar.Domain.Orders;

namespace Returspar.UnitTests.Orders;

// US-1.1 Skicka in returorder (#17): domänreglerna för en ny order.
public class ReturnOrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Ny_order_far_alla_lager_med_status_registrerad()
    {
        var order = Create([new NewBearing(1, "25x52x15 mm", "SN-1"), new NewBearing(2, "50x110x27 mm", "SN-2")]);

        Assert.Equal(2, order.Bearings.Count);
        Assert.All(order.Bearings, b => Assert.Equal(BearingStatus.Registered, b.Status));
    }

    [Fact]
    public void Ny_order_sparar_kund_kontaktperson_och_tidpunkt()
    {
        var order = Create([new NewBearing(1, "25x52x15 mm", "SN-1")]);

        Assert.Equal(7, order.CustomerId);
        Assert.Equal("user-1", order.CreatedById);
        Assert.Equal("Anna Andersson", order.ContactPerson);
        Assert.Equal("IO-55", order.CustomerReference);
        Assert.Equal(Now, order.CreatedAt);
    }

    [Fact]
    public void Order_utan_lager_gar_inte_att_skapa()
    {
        var error = Assert.Throws<DomainRuleException>(() => Create([]));

        Assert.Equal("Lägg till minst ett lager.", error.Message);
    }

    [Fact]
    public void Samma_serienummer_tva_ganger_gar_inte_att_skapa()
    {
        // Mellanslag och små eller stora bokstäver gör inte serienumret till ett annat.
        Assert.Throws<DomainRuleException>(() =>
            Create([new NewBearing(1, "25x52x15 mm", "SN-1"), new NewBearing(1, "25x52x15 mm", " sn-1 ")]));
    }

    [Fact]
    public void Order_utan_kontaktperson_gar_inte_att_skapa()
    {
        Assert.Throws<DomainRuleException>(() =>
            ReturnOrder.Create(7, "user-1", "  ", null, [new NewBearing(1, "25x52x15 mm", "SN-1")], Now));
    }

    [Fact]
    public void Lager_utan_storlek_eller_serienummer_gar_inte_att_skapa()
    {
        Assert.Throws<DomainRuleException>(() => Create([new NewBearing(1, "", "SN-1")]));
        Assert.Throws<DomainRuleException>(() => Create([new NewBearing(1, "25x52x15 mm", " ")]));
    }

    [Fact]
    public void Lager_utan_lagertyp_gar_inte_att_skapa()
    {
        Assert.Throws<DomainRuleException>(() => Create([new NewBearing(0, "25x52x15 mm", "SN-1")]));
    }

    private static ReturnOrder Create(IReadOnlyCollection<NewBearing> bearings) =>
        ReturnOrder.Create(7, "user-1", "Anna Andersson", "IO-55", bearings, Now);
}
