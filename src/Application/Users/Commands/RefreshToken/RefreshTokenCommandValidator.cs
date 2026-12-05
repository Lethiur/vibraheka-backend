using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Users.Commands.RefreshToken;

public class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.Email)
            .ValidEmail()
            .WithMessage(AppErrors.GenericError);
        RuleFor(x => x.RefreshToken).Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(AppErrors.GenericError)
            .MinimumLength(20)
            .WithMessage(AppErrors.GenericError)
            .MaximumLength(4096)
            .WithMessage(AppErrors.GenericError)
            .Must(t => !t.Any(char.IsWhiteSpace)).WithMessage(AppErrors.GenericError)
            // Cognito refresh_token no es JWT; esto valida "forma", no "validez" real.
            .Matches(@"^[A-Za-z0-9+/_=.\-]+$").WithMessage(AppErrors.GenericError);
        ;
    }
}
