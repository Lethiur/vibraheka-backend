using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Domain.Catalog.Ports.Out;

public interface IBundleRegistryPort
{
    Task<Result<BundleEntity>> SaveAsync(BundleEntity bundle, CancellationToken cancellationToken);
    Task<Result<Unit>> DeleteAsync(string bundleId, CancellationToken cancellationToken);
    Task<Result<IEnumerable<BundleEntity>>> GetAllAsync(CancellationToken cancellationToken);
    Task<Result<BundleEntity>> GetByIdAsync(string bundleId, CancellationToken cancellationToken);
    Task<Result<Unit>> ActivateBundleAsync(string bundleId, CancellationToken cancellationToken);
    Task<Result<Unit>> DeactivateBundleAsync(string bundleId, CancellationToken cancellationToken);
    Task<Result<Unit>> UpdateBundleAsync(BundleEntity bundle, CancellationToken cancellationToken);
}
