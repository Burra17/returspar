using FluentValidation;
using Returspar.Domain.Bearings;

namespace Returspar.Application.Bearings;

// Reglerna för en lagerrad, gemensamma för båda anropen. Samma texter och gränser på båda ställena.
// Raderna är nullbara i anropen (en tom rad är ett fel, inte ett serverfel). FluentValidation kör inte en
// barnvaliderare för null, så r är aldrig null här: NotNull före SetValidator ger felet "Raden är tom.".
public sealed class BearingRowValidator<T> : AbstractValidator<T?>
    where T : class, IBearingRow
{
    public BearingRowValidator()
    {
        RuleFor(r => r!.BearingTypeId).GreaterThan(0).WithMessage("Välj lagertyp.");
        RuleFor(r => r!.Size)
            .NotEmpty().WithMessage("Ange storlek.")
            .MaximumLength(Bearing.SizeMaxLength)
            .WithMessage($"Storleken får vara högst {Bearing.SizeMaxLength} tecken.");
        RuleFor(r => r!.SerialNumber)
            .NotEmpty().WithMessage("Ange serienummer.")
            .MaximumLength(Bearing.SerialNumberMaxLength)
            .WithMessage($"Serienumret får vara högst {Bearing.SerialNumberMaxLength} tecken.");
    }
}
