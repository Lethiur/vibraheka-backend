using VibraHeka.Application.Common.Exceptions;

namespace VibraHeka.Application.Users.Commands.UpdateUserProfile;

public sealed class UpdateUserProfileCommandValidator : AbstractValidator<UpdateUserProfileCommand>
{
    public UpdateUserProfileCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;
        // Email
        RuleFor(x => x.Email)
            .NotEmpty()
            .WithErrorCode(UserErrors.InvalidEmail)
            .WithMessage(UserErrors.InvalidEmail)
            .EmailAddress()
            .WithErrorCode(UserErrors.InvalidEmail)
            .WithMessage(UserErrors.InvalidEmail)
            .MaximumLength(320)
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm);

        // Names (optional but validated if present)
        RuleFor(x => x.FirstName)
            .Must(BeEmptyOrNonWhitespace)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName)
            .MaximumLength(100)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName);

        RuleFor(x => x.MiddleName)
            .Must(BeEmptyOrNonWhitespace)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName)
            .MaximumLength(100)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName);

        RuleFor(x => x.LastName)
            .Must(BeEmptyOrNonWhitespace)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName)
            .MaximumLength(100)
            .WithErrorCode(UserErrors.InvalidFullName)
            .WithMessage(UserErrors.InvalidFullName);

        // Bio
        RuleFor(x => x.Bio)
            .MaximumLength(1000)
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm);

        // Profile picture URL (optional)
        RuleFor(x => x.ProfilePictureUrl)
            .MaximumLength(2048)
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm)
            .Must(BeEmptyOrAbsoluteHttpUrl)
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm);

        // Phone number (optional)
        RuleFor(x => x.PhoneNumber)
            .MaximumLength(30)
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm)
            .Matches(@"^\+?[0-9\s\-\(\)]*$")
            .WithErrorCode(UserErrors.InvalidForm)
            .WithMessage(UserErrors.InvalidForm);
    }


    private static bool BeEmptyOrNonWhitespace(string value) =>
        string.IsNullOrEmpty(value) || !string.IsNullOrWhiteSpace(value);

    private static bool BeEmptyOrAbsoluteHttpUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return true;

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
