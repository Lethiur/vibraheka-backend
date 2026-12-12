using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Services;

/// <summary>
/// Creates the external product/price and the corresponding sellable catalog records.
/// </summary>
public sealed class SellableItemRegistrationService(
    IProductCreationWritePort productCreationWritePort,
    ISellableItemPriceWritePort sellableItemPriceWritePort,
    ISellableItemWritePort sellableItemWritePort,
    ICurrentUserService currentUserService,
    IAtomicWriteStore transactionStore,
    ILogger<SellableItemRegistrationService> logger) : ISellableItemRegistrationService
{
    public async Task<Result<Unit>> RegisterAsync(SellableItemRegistrationRequest request, CancellationToken cancellationToken)
    {
        DateTime now = DateTime.UtcNow;
        SellableItemEntity sellableItem = new()
        {
            Name = request.Name,
            SellableItemID = Guid.NewGuid().ToString(),
            Type = request.Type,
            ProductType = request.ProductType,
            ReferenceID = request.ReferenceId,
            IsActive = true,
            Created = now,
            CreatedBy = currentUserService.UserId,
            LastModified = now,
            LastModifiedBy = currentUserService.UserId
        };
        SellableItemPriceEntity priceEntity = new()
        {
            Amount = request.Price,
            SellableItemPriceID = Guid.NewGuid().ToString(),
            Kind = request.Kind,
            SellableItemID = sellableItem.SellableItemID,
            BillingInterval = request.Interval,
            IsActive = true,
            Created = now,
            CreatedBy = currentUserService.UserId,
            LastModified = now,
            LastModifiedBy = currentUserService.UserId
        };

        Result<ProductGatewayCreatedResponseModel> gatewayResult =
            await productCreationWritePort.CreateProductInGatewayAsync(request.GatewayProduct, priceEntity,
                cancellationToken);
        if (gatewayResult.IsFailure)
        {
            return Result.Failure<Unit>(CatalogErrors.FailedToCreateProduct);
        }

        priceEntity.ExternalProductID = gatewayResult.Value.ProductGatewayID;
        priceEntity.ExternalPriceID = gatewayResult.Value.ProductGatewayPriceID;
        sellableItem.ExternalProductID = gatewayResult.Value.ProductGatewayID;

        TransactionalWriteBatch batch = new(Guid.NewGuid().ToString());
        batch.Add(sellableItemWritePort.CreateSellableItem(sellableItem));
        batch.Add(sellableItemPriceWritePort.CreateSellableItemPrice(priceEntity));
        if (request.AdditionalWriteOperations is not null)
        {
            batch.AddRange(request.AdditionalWriteOperations);
        }
        Result<Unit> persistenceResult = await transactionStore.CommitAsync(batch, cancellationToken);
        if (persistenceResult.IsSuccess)
        {
            return persistenceResult;
        }

        Result<Unit> compensationResult = await productCreationWritePort.DeleteProductInGatewayAsync(
            gatewayResult.Value, CancellationToken.None);
        if (compensationResult.IsFailure)
        {
            logger.LogError(
                "Sellable item persistence failed and gateway compensation also failed for product {ProductId}: {Error}",
                gatewayResult.Value.ProductGatewayID, compensationResult.Error);
        }

        return persistenceResult;
    }
}
