using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Application.Events.Commands.AdminUpdateEvent;

public class AdminUpdateEventCommandValidator : AbstractValidator<AdminUpdateEventCommand>
{
    public AdminUpdateEventCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.EventId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(EventErrors.InvalidEventId)
            .Must(id => Guid.TryParse(id, out Guid parsed) && parsed != Guid.Empty)
            .WithMessage(EventErrors.InvalidEventId);

        RuleFor(x => x.EventName)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(EventErrors.InvalidEventName)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(EventErrors.InvalidEventName)
            .MaximumLength(200)
            .WithMessage(EventErrors.InvalidEventName);

        RuleFor(x => x.EventDescription)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(EventErrors.InvalidEventDescription)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(EventErrors.InvalidEventDescription)
            .MaximumLength(2000)
            .WithMessage(EventErrors.InvalidEventDescription);

        RuleFor(x => x.EventDate)
            .Cascade(CascadeMode.Stop)
            .NotEqual(default(DateTimeOffset))
            .WithMessage(EventErrors.InvalidEventDate);

        RuleFor(x => x.Duration)
            .Cascade(CascadeMode.Stop)
            .GreaterThan(0)
            .WithMessage(EventErrors.InvalidEventDuration);

        RuleFor(x => x.EventTimezone)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(EventErrors.InvalidEventTimezone)
            .MaximumLength(100)
            .WithMessage(EventErrors.InvalidEventTimezone)
            .Must(tz => !string.IsNullOrWhiteSpace(tz) && TimeZoneInfo.TryFindSystemTimeZoneById(tz.Trim(), out _))
            .WithMessage(EventErrors.InvalidEventTimezone);
    }
}
