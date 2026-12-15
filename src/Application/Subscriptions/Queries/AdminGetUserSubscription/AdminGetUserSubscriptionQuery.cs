using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Entities;

namespace VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Requests the subscription record for an administrator inspecting a user.
/// </summary>
public sealed record AdminGetUserSubscriptionQuery(string UserId)
    : IRequest<Result<SubscriptionEntity>>, IRequireAdmin;
