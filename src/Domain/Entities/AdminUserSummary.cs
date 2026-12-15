using VibraHeka.Domain.Common.Enums;

namespace VibraHeka.Domain.Entities;

/// <summary>
/// Combines a user entity with its current subscription status for administrative listings.
/// </summary>
public sealed record AdminUserSummary(UserEntity User, SubscriptionStatus? SubscriptionStatus);

/// <summary>
/// Represents one bounded administrative page of user summaries and an internal continuation cursor.
/// </summary>
public sealed record AdminUserPage(IReadOnlyList<AdminUserSummary> Items, string? ContinuationKey);
