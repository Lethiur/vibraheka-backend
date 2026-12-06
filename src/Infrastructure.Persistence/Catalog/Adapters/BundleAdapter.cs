using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Repositories;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace Infrastructure.Persistence.Catalog.Adapters;

public class BundleAdapter(BundleRepository repository) : IBundleRegistryPort
{
    public Task<Result<BundleEntity>> SaveAsync(BundleEntity bundle, CancellationToken cancellationToken) =>
        repository.SaveAsync(bundle, cancellationToken);

    public Task<Result<Unit>> DeleteAsync(string bundleId, CancellationToken cancellationToken) =>
        repository.DeleteAsync(bundleId, cancellationToken);

    public Task<Result<IEnumerable<BundleEntity>>> GetAllAsync(CancellationToken cancellationToken) =>
        repository.GetAllAsync(cancellationToken);

    public Task<Result<BundleEntity>> GetByIdAsync(string bundleId, CancellationToken cancellationToken) =>
        repository.GetByIdAsync(bundleId, cancellationToken);

    public Task<Result<Unit>> ActivateBundleAsync(string bundleId, CancellationToken cancellationToken) =>
        repository.ActivateBundleAsync(bundleId, cancellationToken);

    public Task<Result<Unit>> DeactivateBundleAsync(string bundleId, CancellationToken cancellationToken) =>
        repository.DeactivateBundleAsync(bundleId, cancellationToken);

    public Task<Result<Unit>> UpdateBundleAsync(BundleEntity bundle, CancellationToken cancellationToken) =>
        repository.UpdateBundleAsync(bundle, cancellationToken);
}
