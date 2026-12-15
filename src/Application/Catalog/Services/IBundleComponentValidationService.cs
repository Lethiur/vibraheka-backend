using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Validates that bundle component references resolve to active catalog sellable items.
/// </summary>
public interface IBundleComponentValidationService
{
    Task<Result<Unit>> ValidateActiveComponentsAsync(
        IReadOnlyCollection<BundleComponentInput> components,
        CancellationToken cancellationToken);
}
