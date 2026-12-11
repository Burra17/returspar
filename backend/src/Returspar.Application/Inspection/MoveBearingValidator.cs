using FluentValidation;

namespace Returspar.Application.Inspection;

// US-2.6: att steget finns. Om steget är tillåtet avgör domänen (Bearing.MoveTo), som känner statusen och beslutet.
public sealed class MoveBearingValidator : AbstractValidator<MoveBearingRequest>
{
    public MoveBearingValidator()
    {
        RuleFor(r => r.Status).NotNull().WithMessage("Välj nästa steg.").IsInEnum().WithMessage("Välj nästa steg.");
    }
}