using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Resolves typed bundle component references and ensures every referenced sellable item is active.
/// </summary>
public sealed class BundleComponentValidationService(
    ISellableItemPort sellableItemPort,
    ILogger<BundleComponentValidationService> logger) : IBundleComponentValidationService
{
    public Task<Result<Unit>> ValidateActiveComponentsAsync(
        IReadOnlyCollection<BundleComponentInput> components,
        CancellationToken cancellationToken)
    {
        ProductReference[] distinctProductReferences = components
            .Select(component => new ProductReference(component.ProductType, component.ReferenceId))
            .Distinct()
            .ToArray();

        return sellableItemPort
            .GetSellableItemsByProductReferencesAsync(distinctProductReferences, cancellationToken)
            .Ensure(
                sellables => AreAllComponentsActive(distinctProductReferences, sellables),
                CatalogErrors.SellableItemNotFound)
            .Map(_ => Unit.Value);
    }

    private bool AreAllComponentsActive(
        ProductReference[] distinctProductReferences,
        IReadOnlyCollection<SellableItemEntity> sellables)
    {
        bool allActive = true;

        foreach (ProductReference reference in distinctProductReferences)
        {
            SellableItemEntity[] matches = sellables
                .Where(item =>
                    item.ProductType == reference.ProductType &&
                    item.ReferenceID == reference.ReferenceId)
                .ToArray();

            if (matches.Length == 0)
            {
                allActive = false;
                logger.LogWarning(
                    "Bundle component SellableItem not found for ReferenceId {ReferenceId} and ProductType {ProductType}",
                    reference.ReferenceId,
                    reference.ProductType);
                continue;
            }

            if (!matches.Any(item => item.IsActive))
            {
                allActive = false;
                foreach (SellableItemEntity inactive in matches)
                {
                    logger.LogWarning(
                        "Bundle component SellableItem {SellableItemId} for ReferenceId {ReferenceId} and ProductType {ProductType} is inactive (IsActive={IsActive})",
                        inactive.SellableItemID,
                        reference.ReferenceId,
                        reference.ProductType,
                        inactive.IsActive);
                }
            }
        }

        return allActive;
    }
}
