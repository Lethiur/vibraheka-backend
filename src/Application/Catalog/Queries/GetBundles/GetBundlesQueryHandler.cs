using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Queries.GetBundles;

/// <summary>
/// Composes the public bundle catalog in the application layer, keeping controllers free of
/// persistence orchestration and ensuring a missing sellable is returned as an explicit failure.
/// </summary>
public sealed class GetBundlesQueryHandler(
    IBundleRegistryPort bundleRegistry,
    ISellableItemPort sellableItemPort)
    : IRequestHandler<GetBundlesQuery, Result<IReadOnlyCollection<BundleCatalogResponse>>>
{
    public async Task<Result<IReadOnlyCollection<BundleCatalogResponse>>> Handle(
        GetBundlesQuery request, CancellationToken cancellationToken)
    {
        Result<IEnumerable<BundleEntity>> bundlesResult =
            await bundleRegistry.GetAllAsync(cancellationToken);
        if (bundlesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<BundleCatalogResponse>>(bundlesResult.Error);
        }

        List<BundleEntity> activeBundles = bundlesResult.Value.Where(item => item.IsActive).ToList();
        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await sellableItemPort.GetSellableItemsByReferencesAsync(
                activeBundles.Select(bundle => bundle.BundleID).ToArray(), cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<BundleCatalogResponse>>(sellablesResult.Error);
        }

        Dictionary<string, SellableItemEntity> sellablesByReference = sellablesResult.Value
            .ToDictionary(sellable => sellable.ReferenceID);
        List<BundleCatalogResponse> response = [];
        foreach (BundleEntity bundle in activeBundles)
        {
            SellableItemEntity sellable = sellablesByReference[bundle.BundleID];
            response.Add(new BundleCatalogResponse(
                bundle.BundleID,
                bundle.Name,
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

