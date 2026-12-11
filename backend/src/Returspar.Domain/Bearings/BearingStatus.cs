namespace Returspar.Domain.Bearings;

// Lagrets steg i statusflödet (docs/06), i flödets ordning. Fler steg läggs till med storyerna som använder dem.
// Sparas som text i databasen, så ordningen här kan ändras utan migrering.
public enum BearingStatus
{
    Registered,
    Received,
    Missing,
    Inspected,
    InProgress,
    ReturnedToCustomer,
    Scrapped,
}
