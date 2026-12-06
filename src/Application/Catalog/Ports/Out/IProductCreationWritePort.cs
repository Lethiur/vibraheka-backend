using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Ports.Out;

public interface IProductCreationWritePort
{
    Task<Result<ProductGatewayCreatedResponseModel>> CreateProductInGatewayAsync(ProductEntity productEntity, SellableItemPriceEntity priceEntity, CancellationToken cancellationToken);

    Task<Result<ProductGatewayCreatedResponseModel>> AddSellableItemPriceToProduct(SellableItemPriceEntity price, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the gateway resources created for a sellable item when persistence cannot complete.
    /// </summary>
    Task<Result<Unit>> DeleteProductInGatewayAsync(ProductGatewayCreatedResponseModel product, CancellationToken cancellationToken);

}
