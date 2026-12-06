using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Composes bundle catalog DTOs enriched with sellable identifiers and active prices.
/// </summary>
internal static class BundleCatalogCompositionHelper
{
    internal static async Task<Result<IReadOnlyCollection<BundleCatalogResponse>>> ComposeAsync(
        IReadOnlyCollection<BundleEntity> bundles,
        ISellableItemPort sellableItemPort,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await sellableItemPort.GetSellableItemsByReferencesAsync(
                bundles.Select(bundle => bundle.BundleID).ToArray(),
                cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<BundleCatalogResponse>>(sellablesResult.Error);
        }

        Dictionary<string, SellableItemEntity> sellablesByReference = sellablesResult.Value
            .ToDictionary(sellable => sellable.ReferenceID);
        List<BundleCatalogResponse> response = [];
        foreach (BundleEntity bundle in bundles)
        {
            if (!sellablesByReference.TryGetValue(bundle.BundleID, out SellableItemEntity? sellable))
            {
                return Result.Failure<IReadOnlyCollection<BundleCatalogResponse>>(CatalogErrors.SellableItemNotFound);
            }

            response.Add(new BundleCatalogResponse(
                bundle.BundleID,
                bundle.Name,
                bundle.IsActive,
                SellableItemType.Bundle,
                sellable.SellableItemID,
                sellable.Prices
                    .Where(price => price.IsActive)
                    .Select(price => new BundlePriceResponse(
                        price.SellableItemPriceID,
                        price.Amount.Amount,
                        price.Amount.CurrencyCode.ToString(),
                        price.Kind,
                        price.BillingInterval))
                    .ToArray(),
                bundle.Items.Select(item => new BundleComponentResponse(
                    item.ReferenceID, item.ProductType, item.Quantity)).ToArray()));
        }

        return Result.Success<IReadOnlyCollection<BundleCatalogResponse>>(response);
    }
}
