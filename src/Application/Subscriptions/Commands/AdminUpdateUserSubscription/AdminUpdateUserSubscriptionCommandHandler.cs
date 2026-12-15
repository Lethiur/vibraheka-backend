using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Updates the existing DynamoDB subscription row without invoking Stripe.
/// </summary>
public sealed class AdminUpdateUserSubscriptionCommandHandler(
    ISubscriptionRepository subscriptionRepository,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateUserSubscriptionCommandHandler> logger)
    : IRequestHandler<AdminUpdateUserSubscriptionCommand, Result<Unit>>
{
    /// <summary>
    /// Loads the subscription by user ID, changes only the requested fields, and persists the same record.
    /// </summary>
    public async Task<Result<Unit>> Handle(
        AdminUpdateUserSubscriptionCommand request,
        CancellationToken cancellationToken)
    {
        Result<SubscriptionEntity> subscriptionResult =
            await subscriptionRepository.GetSubscriptionDetailsForUser(request.UserId, cancellationToken);
        if (subscriptionResult.IsFailure)
        {
            logger.LogWarning(
                "Could not update subscription for user {UserId}: {Error}",
                request.UserId,
                subscriptionResult.Error);
            return Result.Failure<Unit>(subscriptionResult.Error);
        }

        SubscriptionEntity subscription = subscriptionResult.Value;
        if (request.EndDate.HasValue)
        {
            subscription.EndDate = request.EndDate.Value;
        }

        if (request.SubscriptionStatus.HasValue)
        {
            subscription.SubscriptionStatus = request.SubscriptionStatus.Value;
        }

        if (request.OrderStatus.HasValue)
        {
            subscription.Status = request.OrderStatus.Value;
        }

        subscription.LastModified = DateTimeOffset.UtcNow;
        subscription.LastModifiedBy = currentUserService.UserId;

        Result<SubscriptionEntity> saveResult =
            await subscriptionRepository.SaveSubscriptionAsync(subscription, cancellationToken);
        if (saveResult.IsFailure)
        {
            logger.LogWarning(
                "Failed to persist subscription update for user {UserId}: {Error}",
                request.UserId,
                saveResult.Error);
            return Result.Failure<Unit>(saveResult.Error);
        }

        return Result.Success(Unit.Value);
    }
}
