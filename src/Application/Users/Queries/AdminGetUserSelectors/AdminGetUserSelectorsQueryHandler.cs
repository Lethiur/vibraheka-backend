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

        if (string.IsNullOrWhiteSpace(request.Search))
        {
            Result<UserPage> pageResult = await userRepository.GetPageAsync(
                request.Limit,
                continuationKey,
                cancellationToken);
            if (pageResult.IsFailure)
            {
                return Result.Failure<AdminUserPage>(pageResult.Error);
            }

            AdminUserSummary[] summaries = await EnrichUsersAsync(pageResult.Value.Items, cancellationToken);
            return Result.Success(new AdminUserPage(summaries, pageResult.Value.ContinuationKey));
        }

        Result<IEnumerable<UserEntity>> allUsersResult = await userRepository.GetAllAsync(cancellationToken);
        if (allUsersResult.IsFailure)
        {
            return Result.Failure<AdminUserPage>(allUsersResult.Error);
        }

        string[] searchTokens = request.Search.Trim().Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        IEnumerable<UserEntity> matchedUsers = allUsersResult.Value
            .Where(user => MatchesAllTokens(user, searchTokens))
            .Take(request.Limit);

        AdminUserSummary[] matchedSummaries = await EnrichUsersAsync(matchedUsers, cancellationToken);
        return Result.Success(new AdminUserPage(matchedSummaries, null));
    }

    private async Task<AdminUserSummary[]> EnrichUsersAsync(
        IEnumerable<UserEntity> users,
        CancellationToken cancellationToken)
    {
        using SemaphoreSlim gate = new(MaxConcurrentSubscriptionLookups);
        return await Task.WhenAll(
            users.Select(user => ResolveUserSummaryAsync(user, gate, cancellationToken)));
    }

    private static bool MatchesAllTokens(UserEntity user, string[] searchTokens) =>
        searchTokens.All(token =>
            ContainsIgnoreCase(user.FirstName, token) ||
            ContainsIgnoreCase(user.MiddleName, token) ||
            ContainsIgnoreCase(user.LastName, token) ||
            ContainsIgnoreCase(user.Email, token));

    private static bool ContainsIgnoreCase(string? value, string token) =>
        !string.IsNullOrEmpty(value) && value.Contains(token, StringComparison.OrdinalIgnoreCase);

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
