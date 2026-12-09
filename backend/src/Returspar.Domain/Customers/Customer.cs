namespace Returspar.Domain.Customers;

// Ett kundföretag som skickar in lager. Alla användare på företaget ser företagets ordrar.
public class Customer
{
    public int Id { get; set; }
    public required string Name { get; set; }
}
