using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Reuses the gateway and persistence workflow shared by products and bundles.
/// </summary>
public interface ISellableItemRegistrationService
{
    Task<Result<Unit>> RegisterAsync(SellableItemRegistrationRequest request, CancellationToken cancellationToken);
}
