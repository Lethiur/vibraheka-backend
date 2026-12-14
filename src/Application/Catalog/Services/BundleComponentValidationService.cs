using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Resolves bundle component references and ensures every referenced sellable item is active.
/// </summary>
public sealed class BundleComponentValidationService(
    ISellableItemPort sellableItemPort,
    ILogger<BundleComponentValidationService> logger) : IBundleComponentValidationService
{
    public Task<Result<Unit>> ValidateActiveComponentsAsync(
        IReadOnlyCollection<BundleComponentInput> components,
        CancellationToken cancellationToken)
    {
        string[] distinctReferenceIds = components
            .Select(component => component.ReferenceId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return sellableItemPort
            .GetSellableItemsByReferencesAsync(distinctReferenceIds, cancellationToken)
            .Ensure(
                sellables => AreAllComponentsActive(distinctReferenceIds, sellables),
                CatalogErrors.SellableItemNotFound)
            .Map(_ => Unit.Value);
    }

    private bool AreAllComponentsActive(
        string[] distinctReferenceIds,
        IReadOnlyCollection<SellableItemEntity> sellables)
    {
        bool allActive = true;

        foreach (string referenceId in distinctReferenceIds)
        {
            SellableItemEntity[] matches = sellables
                .Where(item => item.ReferenceID == referenceId)
                .ToArray();

            if (matches.Length == 0)
            {
                allActive = false;
                logger.LogWarning(
                    "Bundle component SellableItem not found for ReferenceId {ReferenceId}",
                    referenceId);
                continue;
            }

            if (!matches.Any(item => item.IsActive))
            {
                allActive = false;
                foreach (SellableItemEntity inactive in matches)
                {
                    logger.LogWarning(
                        "Bundle component SellableItem {SellableItemId} for ReferenceId {ReferenceId} is inactive (IsActive={IsActive})",
                        inactive.SellableItemID,
                        referenceId,
                        inactive.IsActive);
                }
            }
        }

        return allActive;
    }
}
