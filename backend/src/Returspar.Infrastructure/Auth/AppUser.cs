using Microsoft.AspNetCore.Identity;
using Returspar.Domain.Customers;

namespace Returspar.Infrastructure.Auth;

// Identitys användare med det Returspår behöver: vilket kundföretag en kund tillhör.
// Ligger i Infrastructure, så att Domain inte beror på Identity.
public class AppUser : IdentityUser
{
    // Bara kunder har ett företag. Tekniker och centrumchef arbetar för hela centret.
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
}
