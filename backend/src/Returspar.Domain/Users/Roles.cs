namespace Returspar.Domain.Users;

// De tre rollerna från behörighetsmatrisen i docs/06. Namnen syns i token och i frontenden.
public static class Roles
{
    public const string Customer = "Kund";
    public const string Technician = "Tekniker";
    public const string CenterManager = "Centrumchef";

    public static readonly IReadOnlyList<string> All = [Customer, Technician, CenterManager];
}
