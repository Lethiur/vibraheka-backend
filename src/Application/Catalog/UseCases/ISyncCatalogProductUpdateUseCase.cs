using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.UseCases;

/// <summary>
/// Orchestrates catalog product updates across local atomic persistence and external synchronization.
/// </summary>
public interface ISyncCatalogProductUpdateUseCase
{
    Task<Result<Unit>> UpdateAsync(
        CatalogProductUpdateRequest request,
        CancellationToken cancellationToken);
}
