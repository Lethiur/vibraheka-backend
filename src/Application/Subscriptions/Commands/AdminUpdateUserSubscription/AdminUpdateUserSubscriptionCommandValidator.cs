using VibraHeka.Domain.Subscriptions.Errors;

namespace VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Validates the target user, end date, and enum values before an administrative subscription update.
/// </summary>
public sealed class AdminUpdateUserSubscriptionCommandValidator
    : AbstractValidator<AdminUpdateUserSubscriptionCommand>
{
    /// <summary>
    /// Configures the required target and valid replacement values for an administrator's update.
    /// </summary>
    public AdminUpdateUserSubscriptionCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(command => command.UserId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate)
            .Must(userId => !string.IsNullOrWhiteSpace(userId))
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate)
            .MaximumLength(200)
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);

        RuleFor(command => command.EndDate)
            .Must(endDate => !endDate.HasValue || endDate.Value != default)
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);

        RuleFor(command => command.SubscriptionStatus)
            .Must(status => !status.HasValue || Enum.IsDefined(status.Value))
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);

        RuleFor(command => command.OrderStatus)
            .Must(status => !status.HasValue || Enum.IsDefined(status.Value))
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);

        RuleFor(command => command)
            .Must(command =>
                command.EndDate.HasValue
                || command.SubscriptionStatus.HasValue
                || command.OrderStatus.HasValue)
            .WithMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }
}
