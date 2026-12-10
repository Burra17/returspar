namespace Returspar.Application.Auth;

// Vem som gör anropet, från den verifierade token. Används av filtret som håller företagen isär (US-1.2, MB-1).
public interface ICurrentUser
{
    // Sant för personal (tekniker och centrumchef), och utanför ett anrop, till exempel för seedern vid start.
    bool SeesAllCustomers { get; }

    // Kundens företag. Null för alla som inte är kund med ett företag i sin token.
    int? CustomerId { get; }
}
