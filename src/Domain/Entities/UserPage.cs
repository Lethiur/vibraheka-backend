namespace VibraHeka.Domain.Entities;

/// <summary>
/// Represents one bounded page of users and an internal continuation cursor.
/// The cursor is protected before it is returned to an API consumer.
/// </summary>
public sealed record UserPage(
    IReadOnlyList<UserEntity> Items,
    string? ContinuationKey);
