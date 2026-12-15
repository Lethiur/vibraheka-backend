namespace VibraHeka.Domain.Exceptions;

/// <summary>
/// Compatibility aliases for existing consumers; canonical subscription errors live under
/// <see cref="VibraHeka.Domain.Subscriptions.Errors.SubscriptionErrors"/>.
/// </summary>
public class SubscriptionErrors
{
    public static readonly string NoSubscriptionFound =
        VibraHeka.Domain.Subscriptions.Errors.SubscriptionErrors.NoSubscriptionFound;
    public static readonly string ErrorWhileSubscribing =
        VibraHeka.Domain.Subscriptions.Errors.SubscriptionErrors.ErrorWhileSubscribing;
    public static readonly string SubscriptionIsActive =
        VibraHeka.Domain.Subscriptions.Errors.SubscriptionErrors.SubscriptionIsActive;
    public static readonly string SubscriptionIsCancelled =
        VibraHeka.Domain.Subscriptions.Errors.SubscriptionErrors.SubscriptionIsCancelled;
}
