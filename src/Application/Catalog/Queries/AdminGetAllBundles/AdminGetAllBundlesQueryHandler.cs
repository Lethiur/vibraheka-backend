using CSharpFunctionalExtensions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;

/// <summary>
/// Retrieves all active and inactive catalog bundles for administrators without pricing composition.
/// </summary>
public sealed class AdminGetAllBundlesQueryHandler(
    IBundleRegistryPort bundleRegistry)
    : IRequestHandler<AdminGetAllBundlesQuery, Result<IEnumerable<BundleEntity>>>
{
    public Task<Result<IEnumerable<BundleEntity>>> Handle(
        AdminGetAllBundlesQuery request,
        CancellationToken cancellationToken)
    {
        return bundleRegistry.GetAllAsync(cancellationToken);
    }
}
