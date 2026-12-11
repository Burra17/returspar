using Returspar.Domain.Bearings;

namespace Returspar.Application.Inspection;

// US-2.6: steget lagret ska flyttas till, till exempel "InProgress". Nullbart, så att ett saknat steg blir ett
// valideringsfel vid fältet.
public sealed record MoveBearingRequest(BearingStatus? Status);