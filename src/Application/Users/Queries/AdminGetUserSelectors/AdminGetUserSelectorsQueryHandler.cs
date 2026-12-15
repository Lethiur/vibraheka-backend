using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Common.Interfaces.User;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using VibraHeka.Domain.Users.Errors;

namespace VibraHeka.Application.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Retrieves one bounded scan page containing users of every role and enriches each user with subscription status.
/// </summary>
public sealed class AdminGetUserSelectorsQueryHandler(
    IUserRepository userRepository,
    IUserContinuationTokenProtector tokenProtector,
    ISubscriptionRepository subscriptionRepository,
    ILogger<AdminGetUserSelectorsQueryHandler> logger)
    : IRequestHandler<AdminGetUserSelectorsQuery, Result<AdminUserPage>>
{
    private const int MaxConcurrentSubscriptionLookups = 10;

    /// <summary>
    /// Validates any continuation token after admin authorization, delegates the bounded read, and enriches user subscription statuses.
    /// </summary>
    public async Task<Result<AdminUserPage>> Handle(
        AdminGetUserSelectorsQuery request,
        CancellationToken cancellationToken)
    {
        string? continuationKey = null;
        if (request.ContinuationToken is not null
            && !tokenProtector.TryUnprotect(request.ContinuationToken, out continuationKey))
        {
            return Result.Failure<AdminUserPage>(UserErrors.InvalidContinuationToken);
        }

        Result<UserPage> pageResult = await userRepository.GetPageAsync(
            request.Limit,
            continuationKey,
            cancellationToken);
        if (pageResult.IsFailure)
        {
            return Result.Failure<AdminUserPage>(pageResult.Error);
        }

        using SemaphoreSlim gate = new(MaxConcurrentSubscriptionLookups);
        AdminUserSummary[] summaries = await Task.WhenAll(
            pageResult.Value.Items.Select(user => ResolveUserSummaryAsync(user, gate, cancellationToken)));

        return Result.Success(new AdminUserPage(summaries, pageResult.Value.ContinuationKey));
    }

    private async Task<AdminUserSummary> ResolveUserSummaryAsync(
        UserEntity user,
        SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        SubscriptionStatus? status = await ResolveSubscriptionStatusAsync(user.Id, gate, cancellationToken);
        return new AdminUserSummary(user, status);
    }

    private async Task<SubscriptionStatus?> ResolveSubscriptionStatusAsync(
        string userId,
        SemaphoreSlim gate,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            Result<SubscriptionEntity> subscriptionResult =
                await subscriptionRepository.GetSubscriptionDetailsForUser(userId, cancellationToken);

            if (subscriptionResult.IsSuccess)
            {
                return subscriptionResult.Value.SubscriptionStatus;
            }

            if (subscriptionResult.Error == SubscriptionErrors.NoSubscriptionFound)
            {
                return null;
            }

            logger.LogWarning(
                "Failed to resolve subscription status for user {UserId}: {Error}",
                userId,
                subscriptionResult.Error);
            return null;
        }
        finally
        {
            gate.Release();
        }
    }
}
