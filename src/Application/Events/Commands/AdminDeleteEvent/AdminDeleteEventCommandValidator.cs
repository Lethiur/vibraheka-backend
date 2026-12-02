using FluentValidation;
using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Application.Events.Commands.AdminDeleteEvent;

public class AdminDeleteEventCommandValidator : AbstractValidator<AdminDeleteEventCommand>
{
    public AdminDeleteEventCommandValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty().WithMessage(EventErrors.InvalidEventId)
            .Must(id => Guid.TryParse(id, out Guid parsed) && parsed != Guid.Empty)
            .WithMessage(EventErrors.InvalidEventId);
    }
}
