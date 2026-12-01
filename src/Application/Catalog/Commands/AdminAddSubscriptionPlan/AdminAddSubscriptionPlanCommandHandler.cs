using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using NMoneys;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;

public class AdminAddSubscriptionPlanCommandHandler(
    ISubscriptionPlanPort subscriptionPlanPort,
    IRegisterSellableItemPort SellableItemPort,
    ICurrentUserService CurrentUserService,
    ILogger<AdminAddSubscriptionPlanCommandHandler> Logger)
    : IRequestHandler<AdminAddSubscriptionPlanCommand, Result<string>>
{
    public async Task<Result<string>> Handle(AdminAddSubscriptionPlanCommand request,
        CancellationToken cancellationToken)
    {
        string subscriptionPlanId = Guid.NewGuid().ToString();

        Logger.LogInformation("Creating subscription plan entry {SubscriptionPlanId} with name {Name}",
            subscriptionPlanId, request.Name);

        SubscriptionPlanEntity entity = new()
        {
            SubscriptionPlanID = subscriptionPlanId,
            Name = request.Name,
            Description = request.Description,
            IncludesFullCatalog = request.IncludesFullCatalog,
            IsActive = true,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = CurrentUserService.UserId,
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = CurrentUserService.UserId
        };

        Result<Unit> subscriptionPlanRegistrationAsync =
            await SellableItemPort.RegisterSellableItemAsync(entity, new Money(request.Price, request.CurrencyCode),
                PriceKind.Recurring, request.Interval, cancellationToken);

        if (subscriptionPlanRegistrationAsync.IsFailure)
        {
            Logger.LogWarning("Failed to register sellable item for subscription plan {SubscriptionPlanId}: {Error}",
                subscriptionPlanId, subscriptionPlanRegistrationAsync.Error);
            return Result.Failure<string>(subscriptionPlanRegistrationAsync.Error);
        }

        Result<SubscriptionPlanEntity> saveResult =
            await subscriptionPlanPort.SaveSubscriptionPlanAsync(entity, cancellationToken);
        if (saveResult.IsFailure)
        {
            Logger.LogWarning("Failed to persist subscription plan {SubscriptionPlanId}: {Error}",
                subscriptionPlanId, saveResult.Error);
            return Result.Failure<string>(saveResult.Error);
        }

        Logger.LogInformation("Subscription plan {SubscriptionPlanId} persisted", subscriptionPlanId);
        return Result.Success(entity.SubscriptionPlanID);
    }
}
