namespace Returspar.Infrastructure.Auth;

// Namnen på uppgifterna i access token. Samma namn när token skrivs och när den läses.
public static class ClaimNames
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string CustomerId = "customer_id";
}
