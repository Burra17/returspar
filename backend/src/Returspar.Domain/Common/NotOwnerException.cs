namespace Returspar.Domain.Common;

// Lagret ägs av en annan tekniker (UC-3 2b, MB-3). Blir 403 Forbidden: användaren har rätt roll, men inte
// rätt till just det här lagret. Meddelandet visas för teknikern. Servicen byter ut domänens meddelande mot ett
// som säger vem som äger lagret, eftersom bara den kan slå upp ägarens e-post.
public sealed class NotOwnerException(string message) : Exception(message);
