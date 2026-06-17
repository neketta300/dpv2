using Application.DTOs.Workstation;
using FluentValidation;

namespace Application.Validators;

public class RegisterWorkstationRequestValidator : AbstractValidator<RegisterWorkstationRequest>
{
    public RegisterWorkstationRequestValidator()
    {
        RuleFor(x => x.MachineId)
            .NotEmpty().WithMessage("MachineId is required.")
            .MaximumLength(100);

        RuleFor(x => x.Hostname)
            .NotEmpty().WithMessage("Hostname is required.")
            .MaximumLength(200);

        RuleFor(x => x.IpAddress)
            .NotEmpty().WithMessage("IpAddress is required.")
            .MaximumLength(45);

        RuleFor(x => x.MacAddress)
            .NotEmpty().WithMessage("MacAddress is required.")
            .MaximumLength(17);

        RuleFor(x => x.AgentVersion)
            .NotEmpty().WithMessage("AgentVersion is required.")
            .MaximumLength(50);
    }
}
