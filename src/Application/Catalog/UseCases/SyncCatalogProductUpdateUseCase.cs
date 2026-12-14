using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Common.Extensions.Results;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.UseCases;

/// <summary>
/// Coordinates gateway product changes and atomic updates to catalog entities and sellable items.
/// </summary>
public sealed class SyncCatalogProductUpdateUseCase(
    ISellableItemPort sellableItemPort,
    ISellableItemWritePort sellableItemWritePort,
    ICatalogProductUpdateDispatcher productUpdateDispatcher,
    ILogger<SyncCatalogProductUpdateUseCase> logger) : ISyncCatalogProductUpdateUseCase
{
    public Task<Result<Unit>> UpdateAsync(
        CatalogProductUpdateRequest request,
        CancellationToken cancellationToken)
    {
        bool nameChanged = !string.Equals(
            request.CurrentProduct.Name, request.UpdatedProduct.Name, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(
            request.CurrentProduct.Description, request.UpdatedProduct.Description, StringComparison.Ordinal);
        bool metadataChanged = nameChanged || descriptionChanged;

        TransactionalWriteBatch batch = new(Guid.NewGuid().ToString());
        batch.Add(request.ProductWriteOperation);

        if (!metadataChanged)
        {
            return productUpdateDispatcher.CommitWithExternalSyncAsync(
                batch, request, sellableItem: null, requiresExternalSync: false, cancellationToken);
        }

        return sellableItemPort
            .GetSellableItemByProductReferenceAsync(request.ProductReference, cancellationToken)
            .Map(item => (SellableItemEntity?)item)
            .TapError(error =>
            {
                if (error != CatalogErrors.SellableItemNotFound)
                {
                    logger.LogWarning(
                        "Failed to retrieve sellable item for product reference {ReferenceId}: {Error}",
                        request.ProductReference.ReferenceId, error);
                }
            })
            .OnFailureCompensateWhen(
                error => error == CatalogErrors.SellableItemNotFound,
                _ => (SellableItemEntity?)null)
            .Tap(sellableItem =>
            {
                if (sellableItem is not null && nameChanged)
                {
                    sellableItem.Name = request.UpdatedProduct.Name;
                    sellableItem.LastModified = request.UpdatedProduct.LastModified;
                    sellableItem.LastModifiedBy = request.UpdatedProduct.LastModifiedBy ?? string.Empty;
                    batch.Add(sellableItemWritePort.UpdateSellableItem(sellableItem));
                }
            })
            .Bind(sellableItem => productUpdateDispatcher.CommitWithExternalSyncAsync(
                batch, request, sellableItem, requiresExternalSync: true, cancellationToken));
    }
}
