using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;

/// <summary>
/// Validates existence and deletes an administrative catalog bundle.
/// </summary>
public sealed class AdminDeleteBundleCommandHandler(
    IBundleRegistryPort bundleRegistry,
    ILogger<AdminDeleteBundleCommandHandler> logger)
    : IRequestHandler<AdminDeleteBundleCommand, Result<Unit>>
{
    public Task<Result<Unit>> Handle(AdminDeleteBundleCommand request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Deleting bundle {BundleId}", request.BundleId);

        return Result.SuccessIf(
                Guid.TryParse(request.BundleId, out Guid parsedId) && parsedId != Guid.Empty,
                CatalogErrors.InvalidProductId)
            .Bind(() => bundleRegistry.GetByIdAsync(request.BundleId, cancellationToken)
                .TapError(error => logger.LogWarning("Bundle {BundleId} not found: {Error}",
                    request.BundleId, error)))
            .Bind(_ => bundleRegistry.DeleteAsync(request.BundleId, cancellationToken)
                .TapError(error => logger.LogWarning("Failed to delete bundle {BundleId}: {Error}",
                    request.BundleId, error)))
            .Tap(_ => logger.LogInformation("Bundle {BundleId} successfully deleted", request.BundleId));
    }
}
