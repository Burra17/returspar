namespace Returspar.Domain.Bearings;

// Den fasta listan med skadetyper (kundsvar 5), så att de går att räkna på. Sparas som text i databasen.
public enum DamageType
{
    Cracking,
    Corrosion,
    Wear,
    Overheating,
    Other,
}
