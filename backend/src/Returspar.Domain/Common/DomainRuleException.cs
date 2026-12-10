namespace Returspar.Domain.Common;

// En domänregel bröts. Valideringen i Application ska ha fångat felet innan, så det här är en andra
// spärr: ett felaktigt objekt ska inte gå att skapa, inte ens från kod som hoppar över valideringen.
public sealed class DomainRuleException(string message) : Exception(message);
