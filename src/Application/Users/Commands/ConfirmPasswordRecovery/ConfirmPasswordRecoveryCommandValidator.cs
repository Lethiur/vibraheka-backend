using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Users.Commands.ConfirmPasswordRecovery;

/// <summary>
/// Validator for <see cref="ConfirmPasswordRecoveryCommand"/>.
/// </summary>
public class ConfirmPasswordRecoveryCommandValidator : AbstractValidator<ConfirmPasswordRecoveryCommand>
{
    /// <summary>
    /// Initializes validation rules for password recovery confirmation.
    /// </summary>
    public ConfirmPasswordRecoveryCommandValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.EncryptedToken)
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
