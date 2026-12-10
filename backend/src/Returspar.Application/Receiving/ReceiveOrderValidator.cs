using FluentValidation;
using Returspar.Application.Bearings;
using Returspar.Domain.Bearings;

namespace Returspar.Application.Receiving;

// US-2.1: allt i mottagningen som går att kontrollera utan databasen. Felen hör till fält, till exempel
// ExtraBearings[0].Comment, så att teknikern ser dem vid rätt rad.
public sealed class ReceiveOrderValidator : AbstractValidator<ReceiveOrderRequest>
{
    public const int MaxExtraBearings = 200;

    public ReceiveOrderValidator()
    {
        RuleFor(r => r.ReceivedBearingIds).NotNull().WithMessage("Ange vilka lager som finns i paketet.");

        RuleFor(r => r.ExtraBearings)
            .Must(e => e is null || e.Count <= MaxExtraBearings)
            .WithMessage($"Högst {MaxExtraBearings} extra lager.");

        RuleForEach(r => r.ExtraBearings)
            .NotNull().WithMessage("Raden är tom.")
            .SetValidator(new BearingRowValidator<ExtraBearingRequest>())
            .ChildRules(extra =>
            {
                extra.RuleFor(e => e!.Comment)
                    .NotEmpty().WithMessage("Skriv varför lagret finns med.")
                    .MaximumLength(Bearing.ReceiptCommentMaxLength)
                    .WithMessage($"Kommentaren får vara högst {Bearing.ReceiptCommentMaxLength} tecken.");
            });

        // Samma serienummer två gånger bland de extra lagren. Mot orderns egna lager kontrollerar servicen.
        RuleFor(r => r.ExtraBearings).Custom((extras, context) =>
            context.AddDuplicateSerialNumberFailures(extras, "ExtraBearings"));
    }
}