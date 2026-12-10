namespace Returspar.Domain.Common;

// Steget är inte tillåtet i statusflödet just nu, till exempel en order som redan är mottagen.
// Blir 409 Conflict: anropet var rätt formulerat, men ordern eller lagret är i fel läge.
public sealed class InvalidStatusTransitionException(string message) : Exception(message);
