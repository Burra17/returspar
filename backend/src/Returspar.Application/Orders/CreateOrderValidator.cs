using FluentValidation;
using Returspar.Domain.Bearings;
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
            .ChildRules(bearing =>
            {
                bearing.RuleFor(b => b.BearingTypeId).GreaterThan(0).WithMessage("Välj lagertyp.");
                bearing.RuleFor(b => b.Size)
                    .NotEmpty().WithMessage("Ange storlek.")
                    .MaximumLength(Bearing.SizeMaxLength)
                    .WithMessage($"Storleken får vara högst {Bearing.SizeMaxLength} tecken.");
                bearing.RuleFor(b => b.SerialNumber)
                    .NotEmpty().WithMessage("Ange serienummer.")
                    .MaximumLength(Bearing.SerialNumberMaxLength)
                    .WithMessage($"Serienumret får vara högst {Bearing.SerialNumberMaxLength} tecken.");
            });

        // Samma serienummer två gånger: felet hamnar på den senare raden, så att kunden ser vilken som ska ändras.
        // Mellanslag och stora eller små bokstäver räknas inte, precis som i domänen.
        RuleFor(o => o.Bearings).Custom((bearings, context) =>
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < (bearings?.Count ?? 0); i++)
            {
                var serial = bearings![i]?.SerialNumber?.Trim();
                if (!string.IsNullOrEmpty(serial) && !seen.Add(serial))
                {
                    context.AddFailure($"Bearings[{i}].SerialNumber", "Serienumret finns redan i ordern.");
                }
            }
        });
    }
}
