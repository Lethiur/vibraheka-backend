using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

/// <summary>
/// Updates an existing catalog bundle, validating active component references and synchronizing name changes.
/// </summary>
public sealed class AdminUpdateBundleCommandHandler(
    IBundleRegistryPort bundleRegistry,
    ISellableItemPort sellableItemPort,
    IProductUpdateWritePort productUpdateWritePort,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateBundleCommandHandler> logger)
    : IRequestHandler<AdminUpdateBundleCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(
        AdminUpdateBundleCommand request,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Updating bundle {BundleId}", request.BundleId);

        Result<BundleEntity> existingResult =
            await bundleRegistry.GetByIdAsync(request.BundleId, cancellationToken);
        if (existingResult.IsFailure)
        {
            logger.LogWarning("Bundle {BundleId} not found: {Error}",
                request.BundleId, existingResult.Error);
            return Result.Failure<Unit>(existingResult.Error);
        }

        string[] distinctReferenceIds = request.Components
            .Select(component => component.ReferenceId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await sellableItemPort.GetSellableItemsByReferencesAsync(distinctReferenceIds, cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return Result.Failure<Unit>(sellablesResult.Error);
        }

        HashSet<string> activeReferenceIds = sellablesResult.Value
            .Where(item => item.IsActive)
            .Select(item => item.ReferenceID)
            .ToHashSet(StringComparer.Ordinal);
        if (distinctReferenceIds.Any(referenceId => !activeReferenceIds.Contains(referenceId)))
        {
            return Result.Failure<Unit>(CatalogErrors.SellableItemNotFound);
        }

        BundleEntity existing = existingResult.Value;
        string trimmedName = request.Name.Trim();
        bool nameChanged = !string.Equals(existing.Name, trimmedName, StringComparison.Ordinal);

        Result<SellableItemEntity?> gatewaySyncResult =
            await CatalogProductSyncHelper.ResolveAndSyncGatewayProductAsync(
                sellableItemPort,
                productUpdateWritePort,
                request.BundleId,
                nameChanged,
                descriptionChanged: false,
                trimmedName,
                trimmedName,
                logger,
                cancellationToken);
        if (gatewaySyncResult.IsFailure)
        {
            return Result.Failure<Unit>(gatewaySyncResult.Error);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        string modifiedBy = currentUserService.UserId ?? string.Empty;

        existing.Name = trimmedName;
        existing.Items = request.Components.Select(component => new BundleItemEntity
        {
            BundleItemID = Guid.NewGuid().ToString(),
            BundleID = existing.BundleID,
            ReferenceID = component.ReferenceId,
            ProductType = component.ProductType,
            Quantity = component.Quantity,
            Created = now,
            CreatedBy = modifiedBy,
            LastModified = now,
            LastModifiedBy = modifiedBy
        }).ToList();
        existing.LastModified = now;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult = await bundleRegistry.UpdateBundleAsync(existing, cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update bundle {BundleId}: {Error}",
                request.BundleId, updateResult.Error);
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
