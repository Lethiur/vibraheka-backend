using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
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
        return await BundleCatalogCompositionHelper.ComposeAsync(activeBundles, sellableItemPort, cancellationToken);
    }
}

