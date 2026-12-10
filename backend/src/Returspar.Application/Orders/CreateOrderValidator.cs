using FluentValidation;
using Returspar.Application.Bearings;
using Returspar.Domain.Orders;

namespace Returspar.Application.Orders;

// US-1.1: allt som går att kontrollera utan databasen. Alla fel samlas, så att kunden ser dem på en gång,
// och varje fel hör till ett fält, till exempel Bearings[1].SerialNumber.
public sealed class CreateOrderValidator : AbstractValidator<CreateOrderRequest>
{
    public const int MaxBearings = 200;

    public CreateOrderValidator()
    {
        RuleFor(o => o.ContactPerson)
            .NotEmpty().WithMessage("Ange kontaktperson.")
            .MaximumLength(ReturnOrder.ContactPersonMaxLength)
            .WithMessage($"Kontaktpersonen får vara högst {ReturnOrder.ContactPersonMaxLength} tecken.");

        RuleFor(o => o.CustomerReference)
            .MaximumLength(ReturnOrder.CustomerReferenceMaxLength)
            .WithMessage($"Referensen får vara högst {ReturnOrder.CustomerReferenceMaxLength} tecken.");

        RuleFor(o => o.Bearings)
            .NotEmpty().WithMessage("Lägg till minst ett lager.")
            .Must(b => b is null || b.Count <= MaxBearings).WithMessage($"En order får ha högst {MaxBearings} lager.");

        // En tom rad (null i listan) blir ett fel på raden i stället för ett serverfel.
        RuleForEach(o => o.Bearings)
            .NotNull().WithMessage("Raden är tom.")
            .SetValidator(new BearingRowValidator<CreateOrderBearing>());

        RuleFor(o => o.Bearings).Custom((bearings, context) =>
            context.AddDuplicateSerialNumberFailures(bearings, "Bearings"));
    }
}
