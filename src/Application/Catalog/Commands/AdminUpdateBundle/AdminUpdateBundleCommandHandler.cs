using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

/// <summary>
/// Updates an existing bundle and coordinates its local catalog writes with the gateway product.
/// </summary>
public sealed class AdminUpdateBundleCommandHandler(
    IBundleRegistryPort bundleRegistry,
    IBundleWritePort bundleWritePort,
    ISellableItemPort sellableItemPort,
    ICatalogProductSyncService catalogProductSyncService,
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

        ProductReference[] distinctProductReferences = request.Components
            .Select(component => new ProductReference(component.ProductType, component.ReferenceId))
            .Distinct()
            .ToArray();

        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await sellableItemPort.GetSellableItemsByProductReferencesAsync(
                distinctProductReferences, cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return Result.Failure<Unit>(sellablesResult.Error);
        }

        HashSet<ProductReference> activeReferences = distinctProductReferences
            .Where(reference => sellablesResult.Value.Any(item =>
                item.IsActive &&
                item.ProductType == reference.ProductType &&
                item.ReferenceID == reference.ReferenceId))
            .ToHashSet();
        if (distinctProductReferences.Any(reference => !activeReferences.Contains(reference)))
        {
            return Result.Failure<Unit>(CatalogErrors.SellableItemNotFound);
        }

        BundleEntity existing = existingResult.Value;
        ProductEntity currentProduct = new()
        {
            ID = existing.ID,
            Name = existing.Name,
            Description = existing.Description
        };
        string trimmedName = request.Name.Trim();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string modifiedBy = currentUserService.UserId ?? string.Empty;

        existing.Name = trimmedName;
        existing.Description = trimmedName;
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

        Result<Unit> updateResult = await catalogProductSyncService.UpdateAsync(
            new CatalogProductUpdateRequest
            {
                ProductReference = new ProductReference(ProductType.Bundle, request.BundleId),
                CurrentProduct = currentProduct,
                UpdatedProduct = existing,
                ProductWriteOperation = bundleWritePort.UpdateBundle(existing),
                PersistenceFailureError = CatalogErrors.FailedToUpdateProduct
            },
            cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update bundle {BundleId}: {Error}",
                request.BundleId, updateResult.Error);
        }

        return updateResult;
    }
}
