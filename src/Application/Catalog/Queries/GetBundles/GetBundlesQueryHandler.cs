using CSharpFunctionalExtensions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Queries.GetBundles;

/// <summary>
/// Composes the public bundle catalog in the application layer using domain models, keeping
/// controllers free of persistence orchestration and ensuring a missing sellable is returned as an explicit failure.
/// </summary>
public sealed class GetBundlesQueryHandler(
    IBundleRegistryPort bundleRegistry,
    ISellableItemPort sellableItemPort)
    : IRequestHandler<GetBundlesQuery, Result<IReadOnlyCollection<CatalogBundle>>>
{
    public Task<Result<IReadOnlyCollection<CatalogBundle>>> Handle(
        GetBundlesQuery request, CancellationToken cancellationToken) =>
        bundleRegistry.GetAllAsync(cancellationToken)
            .Map(bundles => bundles.Where(item => item.IsActive).ToArray())
            .Bind(activeBundles => ComposeWithSellablesAsync(activeBundles, cancellationToken));

    private Task<Result<IReadOnlyCollection<CatalogBundle>>> ComposeWithSellablesAsync(
        IReadOnlyCollection<BundleEntity> activeBundles,
        CancellationToken cancellationToken)
    {
        string[] bundleIds = activeBundles
            .Select(bundle => bundle.BundleID)
            .ToArray();

        return sellableItemPort
            .GetSellableItemsByReferencesAsync(bundleIds, cancellationToken)
            .Bind(sellables => PairBundlesWithSellables(activeBundles, sellables));
    }

    private static Result<IReadOnlyCollection<CatalogBundle>> PairBundlesWithSellables(
        IReadOnlyCollection<BundleEntity> activeBundles,
        IReadOnlyCollection<SellableItemEntity> sellables)
    {
        Dictionary<string, SellableItemEntity> sellablesByReference = sellables
            .ToDictionary(sellable => sellable.ReferenceID, StringComparer.Ordinal);

        List<CatalogBundle> response = new(activeBundles.Count);
        foreach (BundleEntity bundle in activeBundles)
        {
            if (!sellablesByReference.TryGetValue(bundle.BundleID, out SellableItemEntity? sellable))
            {
                return Result.Failure<IReadOnlyCollection<CatalogBundle>>(CatalogErrors.SellableItemNotFound);
            }

            response.Add(new CatalogBundle(bundle, WithActivePricesOnly(sellable)));
        }

        return Result.Success<IReadOnlyCollection<CatalogBundle>>(response);
    }

    private static SellableItemEntity WithActivePricesOnly(SellableItemEntity sellable) =>
        new()
        {
            SellableItemID = sellable.SellableItemID,
            Type = sellable.Type,
            ReferenceID = sellable.ReferenceID,
            Name = sellable.Name,
            IsActive = sellable.IsActive,
            ExternalProductID = sellable.ExternalProductID,
            Created = sellable.Created,
            CreatedBy = sellable.CreatedBy,
            LastModified = sellable.LastModified,
            LastModifiedBy = sellable.LastModifiedBy,
            Prices = [.. sellable.Prices.Where(price => price.IsActive)]
        };
}
