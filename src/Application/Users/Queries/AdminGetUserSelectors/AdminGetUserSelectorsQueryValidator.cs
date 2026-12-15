using VibraHeka.Domain.Users.Errors;

namespace VibraHeka.Application.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Restricts each administrative user scan to a finite page size and valid query inputs.
/// </summary>
public sealed class AdminGetUserSelectorsQueryValidator : AbstractValidator<AdminGetUserSelectorsQuery>
{
    /// <summary>
    /// Requires valid query binding, a positive page size no greater than the API's maximum, and non-blank tokens when supplied.
    /// </summary>
    public AdminGetUserSelectorsQueryValidator()
    {
        RuleFor(query => query.HasInvalidLimit)
            .Equal(false)
            .WithMessage(UserErrors.InvalidAdminUserLimit);

        RuleFor(query => query.Limit)
            .InclusiveBetween(1, 100)
            .WithMessage(UserErrors.InvalidAdminUserLimit);

        RuleFor(query => query.ContinuationToken)
            .Must(token => token is null || !string.IsNullOrWhiteSpace(token))
            .WithMessage(UserErrors.InvalidContinuationToken);

        RuleFor(query => query.Search)
            .MaximumLength(200)
            .When(query => query.Search is not null)
            .WithMessage(UserErrors.InvalidAdminUserLimit);
    }
}
