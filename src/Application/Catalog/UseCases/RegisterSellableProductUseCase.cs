using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;

namespace VibraHeka.Application.Catalog.UseCases;

/// <summary>
/// Encapsulates the use case for registering a sellable product in the system.
/// </summary>
/// <remarks>
/// Product and bundle registration share the gateway, price and transactional persistence
/// workflow in <see cref="ISellableItemRegistrationService"/>.
/// </remarks>
public class RegisterSellableProductUseCase(
    ISellableItemRegistrationService registrationService) : IRegisterSellableItemPort
{
    public async Task<Result<Unit>> RegisterSellableItemAsync(ProductEntity entity, ProductType productType,
        Money price, PriceKind kind, BillingInterval? interval,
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
        return await registrationService.RegisterAsync(request, cancellationToken);
    }

}
