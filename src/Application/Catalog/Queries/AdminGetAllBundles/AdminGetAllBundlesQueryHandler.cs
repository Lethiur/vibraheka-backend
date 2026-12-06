using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;

/// <summary>
/// Retrieves all active and inactive catalog bundles enriched with sellable metadata for administrators.
/// </summary>
public sealed class AdminGetAllBundlesQueryHandler(
    IBundleRegistryPort bundleRegistry,
    ISellableItemPort sellableItemPort)
    : IRequestHandler<AdminGetAllBundlesQuery, Result<IReadOnlyCollection<BundleCatalogResponse>>>
{
    public async Task<Result<IReadOnlyCollection<BundleCatalogResponse>>> Handle(
        AdminGetAllBundlesQuery request,
        CancellationToken cancellationToken)
    {
        Result<IEnumerable<BundleEntity>> bundlesResult =
            await bundleRegistry.GetAllAsync(cancellationToken);
        if (bundlesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<BundleCatalogResponse>>(bundlesResult.Error);
        }

        List<BundleEntity> bundles = bundlesResult.Value.ToList();
        return await BundleCatalogCompositionHelper.ComposeAsync(bundles, sellableItemPort, cancellationToken);
    }
}
