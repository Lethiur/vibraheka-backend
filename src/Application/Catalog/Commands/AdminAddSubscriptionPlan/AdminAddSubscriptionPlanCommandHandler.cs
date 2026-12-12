using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using NMoneys;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;

public class AdminAddSubscriptionPlanCommandHandler(
    ISubscriptionPlanWritePort subscriptionPlanWritePort,
    ISellableItemRegistrationService registrationService,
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

        SellableItemRegistrationRequest registrationRequest = new()
        {
            GatewayProduct = entity,
            ReferenceId = subscriptionPlanId,
            Name = entity.Name,
            Type = SellableItemType.SubscriptionPlan,
            ProductType = ProductType.SubscriptionPlan,
            Price = new Money(request.Price, request.CurrencyCode),
            Kind = PriceKind.Recurring,
            Interval = request.Interval,
            AdditionalWriteOperations = [subscriptionPlanWritePort.CreateSubscriptionPlan(entity)]
        };

        Result<Unit> registrationResult = await registrationService.RegisterAsync(
            registrationRequest, cancellationToken);
        if (registrationResult.IsFailure)
        {
            Logger.LogWarning(
                "Failed to register subscription plan {SubscriptionPlanId}: {Error}",
                subscriptionPlanId, registrationResult.Error);
            return Result.Failure<string>(registrationResult.Error);
        }

        Logger.LogInformation("Subscription plan {SubscriptionPlanId} persisted", subscriptionPlanId);
        return Result.Success(subscriptionPlanId);
    }
}
