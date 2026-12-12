using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Common.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Coordinates gateway product changes and atomic updates to catalog entities and sellable items.
/// </summary>
public sealed class CatalogProductSyncService(
    ISellableItemPort sellableItemPort,
    ISellableItemWritePort sellableItemWritePort,
    IProductUpdateWritePort productUpdateWritePort,
    IAtomicWriteStore transactionStore,
    ILogger<CatalogProductSyncService> logger) : ICatalogProductSyncService
{
    public async Task<Result<Unit>> UpdateAsync(
        CatalogProductUpdateRequest request,
        CancellationToken cancellationToken)
    {
        bool nameChanged = !string.Equals(
            request.CurrentProduct.Name, request.UpdatedProduct.Name, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(
            request.CurrentProduct.Description, request.UpdatedProduct.Description, StringComparison.Ordinal);
        SellableItemEntity? sellableItem = null;
        bool gatewayProductUpdated = false;
        TransactionalWriteBatch batch = new(Guid.NewGuid().ToString());
        batch.Add(request.ProductWriteOperation);

        if (nameChanged || descriptionChanged)
        {
            Result<SellableItemEntity> sellableItemResult =
                await sellableItemPort.GetSellableItemByProductReferenceAsync(
                    request.ProductReference, cancellationToken);

            if (sellableItemResult.IsFailure && sellableItemResult.Error != CatalogErrors.SellableItemNotFound)
            {
                logger.LogWarning(
                    "Failed to retrieve sellable item for product reference {ReferenceId}: {Error}",
                    request.ProductReference.ReferenceId, sellableItemResult.Error);
                return Result.Failure<Unit>(sellableItemResult.Error);
            }

            if (sellableItemResult.IsSuccess)
            {
                sellableItem = sellableItemResult.Value;
                if (nameChanged)
                {
                    sellableItem.Name = request.UpdatedProduct.Name;
                    sellableItem.LastModified = request.UpdatedProduct.LastModified;
                    sellableItem.LastModifiedBy = request.UpdatedProduct.LastModifiedBy ?? string.Empty;
                    batch.Add(sellableItemWritePort.UpdateSellableItem(sellableItem));
                }

                if (!string.IsNullOrWhiteSpace(sellableItem.ExternalProductID))
                {
                    Result<Unit> gatewayUpdateResult = await productUpdateWritePort.UpdateProductInGatewayAsync(
                        sellableItem.ExternalProductID,
                        request.UpdatedProduct.Name,
                        request.UpdatedProduct.Description,
                        cancellationToken);

                    if (gatewayUpdateResult.IsFailure)
                    {
                        logger.LogWarning(
                            "Failed to update gateway product {ExternalProductId} for reference {ReferenceId}: {Error}",
                            sellableItem.ExternalProductID,
                            request.ProductReference.ReferenceId,
                            gatewayUpdateResult.Error);
                        return Result.Failure<Unit>(CatalogErrors.FailedToUpdateProduct);
                    }

                    gatewayProductUpdated = true;
                }
            }
        }

        Result<Unit> persistenceResult;
        try
        {
            persistenceResult = await transactionStore.CommitAsync(batch, cancellationToken);
        }
        catch (OperationCanceledException) when (gatewayProductUpdated)
        {
            if (sellableItem is not null)
            {
                await CompensateGatewayUpdateAsync(sellableItem, request.CurrentProduct, request.ProductReference);
            }
            throw;
        }

        if (persistenceResult.IsSuccess)
        {
            return persistenceResult;
        }

        if (gatewayProductUpdated && sellableItem is not null)
        {
            await CompensateGatewayUpdateAsync(sellableItem, request.CurrentProduct, request.ProductReference);
        }

        string persistenceError = persistenceResult.Error == DomainErrors.GenericError
            ? request.PersistenceFailureError
            : persistenceResult.Error;
        return Result.Failure<Unit>(persistenceError);
    }

    private async Task CompensateGatewayUpdateAsync(
        SellableItemEntity sellableItem,
        ProductEntity currentProduct,
        ProductReference productReference)
    {
        Result<Unit> compensationResult = await productUpdateWritePort.UpdateProductInGatewayAsync(
            sellableItem.ExternalProductID,
            currentProduct.Name,
            currentProduct.Description,
            CancellationToken.None);

        if (compensationResult.IsFailure)
        {
            logger.LogError(
                "Catalog update failed and gateway compensation also failed for product {ExternalProductId}, reference {ReferenceId}: {Error}",
                sellableItem.ExternalProductID,
                productReference.ReferenceId,
                compensationResult.Error);
        }
    }
}
