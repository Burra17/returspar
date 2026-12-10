using FluentValidation;
using Returspar.Domain.Bearings;

namespace Returspar.Application.Inspection;

// US-2.2: allt i beslutet som går att kontrollera utan databasen, med felen vid sina fält. Samma regler
// finns i domänen (Decision.Create), som skydd om något anropar den utan att validera först.
public sealed class RecordDecisionValidator : AbstractValidator<RecordDecisionRequest>
{
    public RecordDecisionValidator()
    {
        RuleFor(r => r.DamageClass)
            .NotNull().WithMessage("Välj skadeklass.")
            .InclusiveBetween(Decision.MinDamageClass, Decision.MaxDamageClass).WithMessage("Välj skadeklass.");

        RuleFor(r => r.Outcome).NotNull().WithMessage("Välj beslut.").IsInEnum().WithMessage("Välj beslut.");

        RuleFor(r => r.DeviationReason)
            .NotEmpty().WithMessage("Skriv varför du avviker.")
            .When(DeviatesFromSuggestion);

        RuleFor(r => r.DamageTypes)
            .NotEmpty().WithMessage("Välj minst en skadetyp.")
            .When(r => r.Outcome is DecisionOutcome.Scrap or DecisionOutcome.Repair);
        RuleForEach(r => r.DamageTypes).IsInEnum().WithMessage("Okänd skadetyp.");

        RuleFor(r => r.DeviationReason).MaximumLength(Decision.ReasonMaxLength)
            .WithMessage($"Motiveringen får vara högst {Decision.ReasonMaxLength} tecken.");
        RuleFor(r => r.CustomerComment).MaximumLength(Decision.CommentMaxLength)
            .WithMessage($"Kommentaren får vara högst {Decision.CommentMaxLength} tecken.");
        RuleFor(r => r.InternalComment).MaximumLength(Decision.CommentMaxLength)
            .WithMessage($"Kommentaren får vara högst {Decision.CommentMaxLength} tecken.");
    }

    // Bara när klass och beslut är giltiga. Annars har de redan sina egna fel.
    private static bool DeviatesFromSuggestion(RecordDecisionRequest r) =>
        r.DamageClass is >= Decision.MinDamageClass and <= Decision.MaxDamageClass
        && r.Outcome is { } outcome && Enum.IsDefined(outcome)
        && outcome != Decision.SuggestedOutcome(r.DamageClass.Value);
}
