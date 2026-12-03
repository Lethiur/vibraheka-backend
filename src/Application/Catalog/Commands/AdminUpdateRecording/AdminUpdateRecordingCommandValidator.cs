using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;

public class AdminUpdateRecordingCommandValidator : AbstractValidator<AdminUpdateRecordingCommand>
{
    public AdminUpdateRecordingCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.RecordingId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(RecordingErrors.InvalidRecordingId)
            .Must(id => Guid.TryParse(id, out Guid parsed) && parsed != Guid.Empty)
            .WithMessage(RecordingErrors.InvalidRecordingId);

        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(RecordingErrors.InvalidName)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(RecordingErrors.InvalidName)
            .MaximumLength(200)
            .WithMessage(RecordingErrors.InvalidName);

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(RecordingErrors.InvalidDescription)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(RecordingErrors.InvalidDescription)
            .MaximumLength(2000)
            .WithMessage(RecordingErrors.InvalidDescription);

        RuleFor(x => x.Type)
            .Cascade(CascadeMode.Stop)
            .IsInEnum()
            .WithMessage(RecordingErrors.InvalidType);

        RuleFor(x => x.Tier)
            .Cascade(CascadeMode.Stop)
            .IsInEnum()
            .WithMessage(RecordingErrors.InvalidTier);
    }
}
