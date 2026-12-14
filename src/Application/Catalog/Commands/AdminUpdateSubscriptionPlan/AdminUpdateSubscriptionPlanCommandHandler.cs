using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;

public sealed class AdminUpdateSubscriptionPlanCommandHandler(
    ISubscriptionPlanPort subscriptionPlanPort,
    ISubscriptionPlanWritePort subscriptionPlanWritePort,
    ISyncCatalogProductUpdateUseCase syncCatalogProductUpdateUseCase,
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
        ProductEntity currentProduct = new()
        {
            ID = existing.ID,
            Name = existing.Name,
            Description = existing.Description
        };
        string trimmedName = request.Name.Trim();
        string trimmedDescription = request.Description.Trim();
        string modifiedBy = currentUserService.UserId ?? string.Empty;
        DateTimeOffset modifiedAt = DateTimeOffset.UtcNow;

        existing.Name = trimmedName;
        existing.Description = trimmedDescription;
        existing.IncludesFullCatalog = request.IncludesFullCatalog;
        existing.LastModified = modifiedAt;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult = await syncCatalogProductUpdateUseCase.UpdateAsync(
            new CatalogProductUpdateRequest
            {
                ProductReference = new ProductReference(ProductType.SubscriptionPlan, request.SubscriptionPlanId),
                CurrentProduct = currentProduct,
                UpdatedProduct = existing,
                ProductWriteOperation = subscriptionPlanWritePort.UpdateSubscriptionPlan(existing),
                PersistenceFailureError = CatalogErrors.FailedToUpdateProduct
            },
            cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update subscription plan {SubscriptionPlanId}: {Error}",
                request.SubscriptionPlanId, updateResult.Error);
        }

        return updateResult;
    }
}
