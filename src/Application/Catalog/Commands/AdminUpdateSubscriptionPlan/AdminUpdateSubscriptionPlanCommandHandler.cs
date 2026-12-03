using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;

public sealed class AdminUpdateSubscriptionPlanCommandHandler(
    ISubscriptionPlanPort subscriptionPlanPort,
    ISellableItemPort sellableItemPort,
    IProductUpdateWritePort productUpdateWritePort,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateSubscriptionPlanCommandHandler> logger)
    : IRequestHandler<AdminUpdateSubscriptionPlanCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(
        AdminUpdateSubscriptionPlanCommand request,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Updating subscription plan {SubscriptionPlanId}", request.SubscriptionPlanId);

        Result<SubscriptionPlanEntity> existingResult =
            await subscriptionPlanPort.GetByIdAsync(request.SubscriptionPlanId, cancellationToken);

        if (existingResult.IsFailure)
        {
            logger.LogWarning("Subscription plan {SubscriptionPlanId} not found: {Error}",
                request.SubscriptionPlanId, existingResult.Error);
            return Result.Failure<Unit>(existingResult.Error);
        }

        SubscriptionPlanEntity existing = existingResult.Value;
        string trimmedName = request.Name.Trim();
        string trimmedDescription = request.Description.Trim();

        bool nameChanged = !string.Equals(existing.Name, trimmedName, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(existing.Description, trimmedDescription, StringComparison.Ordinal);

        Result<SellableItemEntity?> gatewaySyncResult =
            await CatalogProductSyncHelper.ResolveAndSyncGatewayProductAsync(
                sellableItemPort,
                productUpdateWritePort,
                request.SubscriptionPlanId,
                nameChanged,
                descriptionChanged,
                trimmedName,
                trimmedDescription,
                logger,
                cancellationToken);

        if (gatewaySyncResult.IsFailure)
        {
            return Result.Failure<Unit>(gatewaySyncResult.Error);
        }

        string modifiedBy = currentUserService.UserId ?? string.Empty;

        existing.Name = trimmedName;
        existing.Description = trimmedDescription;
        existing.IncludesFullCatalog = request.IncludesFullCatalog;
        existing.LastModified = DateTimeOffset.UtcNow;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult =
            await subscriptionPlanPort.UpdateSubscriptionPlanAsync(existing, cancellationToken);

        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update subscription plan {SubscriptionPlanId}: {Error}",
                request.SubscriptionPlanId, updateResult.Error);
            return Result.Failure<Unit>(updateResult.Error);
        }

        return await CatalogProductSyncHelper.SyncSellableItemNameAsync(
            sellableItemPort,
            gatewaySyncResult.Value,
            nameChanged,
            trimmedName,
            modifiedBy,
            logger,
            cancellationToken);
    }
}
