using CSharpFunctionalExtensions;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Retrieves a user's subscription record without making external payment-provider calls.
/// </summary>
public sealed class AdminGetUserSubscriptionQueryHandler(ISubscriptionRepository subscriptionRepository)
    : IRequestHandler<AdminGetUserSubscriptionQuery, Result<SubscriptionEntity>>
{
    /// <summary>
    /// Preserves the repository's domain error so the API can return the appropriate status.
    /// </summary>
    public async Task<Result<SubscriptionEntity>> Handle(
        AdminGetUserSubscriptionQuery request,
        CancellationToken cancellationToken)
    {
        return await subscriptionRepository.GetSubscriptionDetailsForUser(request.UserId, cancellationToken);
    }
}
