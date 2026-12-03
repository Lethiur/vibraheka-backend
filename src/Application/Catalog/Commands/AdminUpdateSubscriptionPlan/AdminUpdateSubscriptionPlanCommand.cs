using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;

public sealed record AdminUpdateSubscriptionPlanCommand(
    string SubscriptionPlanId,
    string Name,
    string Description,
    bool IncludesFullCatalog) : IRequest<Result<Unit>>, IRequireAdmin;
