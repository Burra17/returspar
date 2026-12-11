namespace Returspar.Application.SavedSteel;

// En rad per företag och månad (yyyy-MM), nyast först. Kunden får bara sitt eget företag (MB-1).
public sealed record SavedSteelResponse(string CustomerName, string Month, decimal Kg);