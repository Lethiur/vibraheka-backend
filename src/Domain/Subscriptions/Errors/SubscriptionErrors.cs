namespace VibraHeka.Domain.Subscriptions.Errors;

/// <summary>
/// Stable domain error codes for subscription operations.
/// </summary>
public static class SubscriptionErrors
{
    public const string NoSubscriptionFound = "S-000";
    public const string ErrorWhileSubscribing = "S-001";
    public const string SubscriptionIsActive = "S-002";
    public const string SubscriptionIsCancelled = "S-003";
    public const string InvalidAdminSubscriptionUpdate = "S-004";
}
