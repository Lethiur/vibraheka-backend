using VibraHeka.Domain.Subscriptions.Errors;

namespace VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Validates the target user identifier before an administrative subscription lookup.
/// </summary>
public sealed class AdminGetUserSubscriptionQueryValidator
    : AbstractValidator<AdminGetUserSubscriptionQuery>
{
    /// <summary>
    /// Requires a non-blank target user identifier within the supported maximum length.
    /// </summary>
    public AdminGetUserSubscriptionQueryValidator()
    {
        RuleFor(query => query.UserId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate)
            .Must(userId => !string.IsNullOrWhiteSpace(userId))
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate)
            .MaximumLength(200)
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }
}
