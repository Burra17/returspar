using FluentValidation;

namespace Returspar.Application.Inspection;

// US-2.2: allt i beslutet som går att kontrollera utan databasen, med felen vid sina fält.
public sealed class RecordDecisionValidator : AbstractValidator<RecordDecisionRequest>
{
}
