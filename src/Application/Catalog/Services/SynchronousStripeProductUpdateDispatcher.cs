using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Common.Errors;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Synchronously updates the external Stripe product before committing the local write batch,
/// compensating the gateway product if local persistence fails or is cancelled.
/// </summary>
public sealed class SynchronousStripeProductUpdateDispatcher(
    IProductUpdateWritePort productUpdateWritePort,
    IAtomicWriteStore transactionStore,
    ILogger<SynchronousStripeProductUpdateDispatcher> logger) : ICatalogProductUpdateDispatcher
{
    public async Task<Result<Unit>> CommitWithExternalSyncAsync(
        TransactionalWriteBatch batch,
        CatalogProductUpdateRequest request,
        SellableItemEntity? sellableItem,
        bool requiresExternalSync,
        CancellationToken cancellationToken)
    {
        bool gatewayProductUpdated = false;
        if (requiresExternalSync &&
            sellableItem is not null &&
            !string.IsNullOrWhiteSpace(sellableItem.ExternalProductID))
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
