using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Coordinates external product updates with atomic local catalog persistence.
/// </summary>
public interface ICatalogProductSyncService
{
    Task<Result<Unit>> UpdateAsync(CatalogProductUpdateRequest request, CancellationToken cancellationToken);
}
