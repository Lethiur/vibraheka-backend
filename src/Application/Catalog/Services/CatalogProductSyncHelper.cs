using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.Catalog.Services;

internal static class CatalogProductSyncHelper
{
    internal static async Task<Result<SellableItemEntity?>> ResolveAndSyncGatewayProductAsync(
        ISellableItemPort sellableItemPort,
        IProductUpdateWritePort productUpdateWritePort,
        string referenceId,
        bool nameChanged,
        bool descriptionChanged,
        string name,
        string description,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (!nameChanged && !descriptionChanged)
        {
            return Result.Success<SellableItemEntity?>(null);
        }

        Result<SellableItemEntity> sellableItemResult =
            await sellableItemPort.GetSellableItemByReferenceAsync(referenceId, cancellationToken);

        if (sellableItemResult.IsFailure)
        {
            if (sellableItemResult.Error != CatalogErrors.SellableItemNotFound)
            {
                logger.LogWarning("Failed to retrieve sellable item for reference {ReferenceId}: {Error}",
                    referenceId, sellableItemResult.Error);
                return Result.Failure<SellableItemEntity?>(sellableItemResult.Error);
            }

            return Result.Success<SellableItemEntity?>(null);
        }

        SellableItemEntity sellableItem = sellableItemResult.Value;

        if (!string.IsNullOrWhiteSpace(sellableItem.ExternalProductID))
        {
            Result<Unit> gatewayUpdateResult = await productUpdateWritePort.UpdateProductInGatewayAsync(
                sellableItem.ExternalProductID,
                name,
                description,
                cancellationToken);

            if (gatewayUpdateResult.IsFailure)
            {
                logger.LogWarning("Failed to update Stripe product {ExternalProductId} for reference {ReferenceId}: {Error}",
                    sellableItem.ExternalProductID, referenceId, gatewayUpdateResult.Error);
                return Result.Failure<SellableItemEntity?>(CatalogErrors.FailedToUpdateProduct);
            }
        }

        return Result.Success<SellableItemEntity?>(sellableItem);
    }

    internal static async Task<Result<Unit>> SyncSellableItemNameAsync(
        ISellableItemPort sellableItemPort,
        SellableItemEntity? sellableItem,
        bool nameChanged,
        string newName,
        string modifiedBy,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (!nameChanged || sellableItem is null)
        {
            return Result.Success(Unit.Value);
        }

        Result<Unit> updateNameResult = await sellableItemPort.UpdateNameAsync(
            sellableItem.SellableItemID,
            newName,
            modifiedBy,
            cancellationToken);

        if (updateNameResult.IsFailure)
        {
            logger.LogWarning("Failed to update sellable item {SellableItemId} name: {Error}",
                sellableItem.SellableItemID, updateNameResult.Error);
            return Result.Failure<Unit>(updateNameResult.Error);
        }

        return Result.Success(Unit.Value);
    }
}
