using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using NMoneys;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.UseCases;

/// <summary>
/// Encapsulates the use case for registering a sellable product/bundle/plan in the gateway and local catalog.
/// </summary>
public sealed class RegisterSellableProductUseCase(
    IProductCreationWritePort productCreationWritePort,
    ISellableItemPriceWritePort sellableItemPriceWritePort,
    ISellableItemWritePort sellableItemWritePort,
    ICurrentUserService currentUserService,
    IAtomicWriteStore transactionStore,
    ILogger<RegisterSellableProductUseCase> logger) : IRegisterSellableProductUseCase, IRegisterSellableItemPort
{
    public async Task<Result<Unit>> RegisterAsync(
        SellableItemRegistrationRequest request,
        CancellationToken cancellationToken)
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

    public Task<Result<Unit>> RegisterSellableItemAsync(
        ProductEntity entity,
        ProductType productType,
        Money price,
        PriceKind kind,
        BillingInterval? interval,
        CancellationToken cancellationToken)
    {
        SellableItemType type = kind == PriceKind.Recurring
            ? SellableItemType.SubscriptionPlan
            : SellableItemType.Product;
        SellableItemRegistrationRequest request = new()
        {
            GatewayProduct = entity,
            ReferenceId = entity.ID,
            Name = entity.Name,
            Type = type,
            ProductType = productType,
            Price = price,
            Kind = kind,
            Interval = interval
        };
        return RegisterAsync(request, cancellationToken);
    }
}
