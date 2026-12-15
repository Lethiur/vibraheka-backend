using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;

namespace VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Replaces the subscription end date and statuses for one user's existing subscription record.
/// </summary>
public sealed record AdminUpdateUserSubscriptionCommand(
    string UserId,
    DateTimeOffset? EndDate,
    SubscriptionStatus? SubscriptionStatus,
    OrderStatus? OrderStatus) : IRequest<Result<Unit>>, IRequireAdmin;
