using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Factories;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

/// <summary>
/// Updates an existing bundle and coordinates its local catalog writes with the gateway product.
/// </summary>
public sealed class AdminUpdateBundleCommandHandler(
    IBundleRegistryPort bundleRegistry,
    IBundleWritePort bundleWritePort,
    IBundleComponentValidationService bundleComponentValidationService,
    ISyncCatalogProductUpdateUseCase syncCatalogProductUpdateUseCase,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateBundleCommandHandler> logger)
    : IRequestHandler<AdminUpdateBundleCommand, Result<Unit>>
{
    public Task<Result<Unit>> Handle(
        AdminUpdateBundleCommand request,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Updating bundle {BundleId}", request.BundleId);

        return bundleRegistry.GetByIdAsync(request.BundleId, cancellationToken)
            .TapError(error => logger.LogWarning("Bundle {BundleId} not found: {Error}",
                request.BundleId, error))
            .Bind(existing => bundleComponentValidationService
                .ValidateActiveComponentsAsync(request.Components, cancellationToken)
                .Bind(_ =>
                {
                    BundleEntity updated = BundleFactory.CreateUpdated(
                        existing,
                        request.Name,
                        request.Description,
                        request.Components,
                        currentUserService.UserId,
                        DateTimeOffset.UtcNow);

                    return syncCatalogProductUpdateUseCase.UpdateAsync(
                            new CatalogProductUpdateRequest
                            {
                                ProductReference = new ProductReference(ProductType.Bundle, request.BundleId),
                                CurrentProduct = existing,
                                UpdatedProduct = updated,
                                ProductWriteOperation = bundleWritePort.UpdateBundle(updated),
                                PersistenceFailureError = CatalogErrors.FailedToUpdateProduct
                            },
                            cancellationToken)
                        .TapError(error => logger.LogWarning("Failed to update bundle {BundleId}: {Error}",
                            request.BundleId, error));
                }));
    }
}
