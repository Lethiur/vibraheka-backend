using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Users.Commands.ChangeAuthenticatedPassword;

/// <summary>
/// Validator for <see cref="ChangeAuthenticatedPasswordCommand"/>.
/// </summary>
public class ChangeAuthenticatedPasswordCommandValidator : AbstractValidator<ChangeAuthenticatedPasswordCommand>
{
    /// <summary>
    /// Initializes validation rules for authenticated password change requests.
    /// </summary>
    public ChangeAuthenticatedPasswordCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .WithMessage(AppErrors.GenericError)
            .NotNull()
            .WithMessage(AppErrors.GenericError);

        RuleFor(x => x.NewPassword)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(AppErrors.GenericError)
            .NotNull()
            .WithMessage(AppErrors.GenericError)
            .MinimumLength(6)
            .WithMessage(AppErrors.GenericError);

        RuleFor(x => x.NewPasswordConfirmation)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(AppErrors.GenericError)
            .NotNull()
            .WithMessage(AppErrors.GenericError)
            .MinimumLength(6)
            .WithMessage(AppErrors.GenericError)
            .Equal(x => x.NewPassword)
            .WithMessage(AppErrors.GenericError);
    }
}
