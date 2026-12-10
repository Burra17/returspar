namespace Returspar.Domain.Common;

// Lagret ägs av en annan tekniker (UC-3 2b, MB-3). Blir 403 Forbidden: användaren har rätt roll, men inte
// rätt till just det här lagret. Meddelandet visas för teknikern, så det säger vem som äger lagret om det går.
public sealed class NotOwnerException(string message) : Exception(message);
