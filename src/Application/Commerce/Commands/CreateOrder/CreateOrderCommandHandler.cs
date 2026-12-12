using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Commerce.Models;
using VibraHeka.Application.Commerce.Ports.Out;
using VibraHeka.Application.Payments.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Commerce.Entities;
using VibraHeka.Domain.Commerce.Errors;
using VibraHeka.Domain.Commerce.Factories;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Payments.Entities;
using VibraHeka.Domain.Payments.Models;
using VibraHeka.Domain.Payments.Ports.Out;
using VibraHeka.Domain.Payments.Services;

namespace VibraHeka.Application.Commerce.Commands.CreateOrder;

public class CreateOrderCommandHandler(
    CustomerService customerService,
    IAtomicWriteStore transactionStore,
    ISellableItemPricePort sellableItemPricePort,
    ISellableItemPort sellableItemPort,
    IBundleRegistryPort bundleRegistry,
    IOrderWritePort orderWritePort,
    IOrderLineWritePort orderLineWritePort,
    IPaymentAttemptWritePort paymentAttemptWritePort,
    IPaymentsPort paymentsPort,
    ICurrentUserService currentUserService) : IRequestHandler<CreateOrderCommand, Result<OrderCheckoutModel>>
{
    public async Task<Result<OrderCheckoutModel>> Handle(CreateOrderCommand request,
        CancellationToken cancellationToken)
    {
        if (request.dto.OrderLines.Count == 0)
        {
            return Result.Failure<OrderCheckoutModel>(CommerceErrors.InvalidOrderLines);
        }

        (bool _, bool userRetrievalFailure, UserEntity userEntity) =
            await customerService.GetCustomerByUserIDAsync(currentUserService.UserId!, cancellationToken);

        if (userRetrievalFailure)
        {
            return Result.Failure<OrderCheckoutModel>(CommerceErrors.FailedToOperateWithOrderLines);
        }

        OrderEntity orderEntity = OrderFactory.ForUser(currentUserService.UserId!);
        List<OrderLineEntity> orderLines = [];
        List<(OrderLineEntity OrderLine, BundleEntity Bundle)> bundleLines = [];

        foreach (CreateOrderLineDTO orderLine in request.dto.OrderLines)
        {
            Result<OrderLineEntity> orderLineResult = await GetOrderLineAsync(orderLine, cancellationToken);
            if (orderLineResult.IsFailure)
            {
                return Result.Failure<OrderCheckoutModel>(orderLineResult.Error);
            }
            OrderLineEntity orderLineEntity = orderLineResult.Value;
            orderLineEntity.Quantity = orderLine.Quantity;
            orderLineEntity.Subtotal = new Money(
                orderLineEntity.UnitPrice.Amount * orderLine.Quantity,
                orderLineEntity.UnitPrice.CurrencyCode);
            // Taxes and discounts retain their current values; only the quantity-based
            // base amount changes so the persisted total matches the payment quantity.
            orderLineEntity.Total = orderLineEntity.Subtotal
                - orderLineEntity.DiscountAmount
                + orderLineEntity.TaxAmount;

            if (orderLineEntity.Type == SellableItemType.Bundle)
            {
                Result<BundleEntity> bundleResult = await bundleRegistry.GetByIdAsync(
                    orderLineEntity.ReferenceID, cancellationToken);
                if (bundleResult.IsFailure)
                {
                    return Result.Failure<OrderCheckoutModel>(CommerceErrors.FailedToOperateWithOrderLines);
                }

                if (!bundleResult.Value.IsActive)
                {
                    return Result.Failure<OrderCheckoutModel>(CatalogErrors.BundleNotFound);
                }

                bundleLines.Add((orderLineEntity, bundleResult.Value));
            }

            orderLines.Add(orderLineEntity);
        }

        // OrderEntity aggregates monetary values with currency-sensitive arithmetic.
        // Reject mixed-currency carts before building the order or starting payment.
        CurrencyIsoCode orderCurrency = orderLines[0].UnitPrice.CurrencyCode;
        if (orderLines.Any(orderLine => orderLine.UnitPrice.CurrencyCode != orderCurrency))
        {
            return Result.Failure<OrderCheckoutModel>(CommerceErrors.InvalidOrderLines);
        }

        ProductReference[] componentReferences = bundleLines
            .SelectMany(bundleLine => bundleLine.Bundle.Items)
            .Select(item => new ProductReference(item.ProductType, item.ReferenceID))
            .Distinct()
            .ToArray();

        Dictionary<ProductReference, SellableItemEntity> sellablesByReference = [];
        if (componentReferences.Length > 0)
        {
            Result<IReadOnlyCollection<SellableItemEntity>> componentsResult =
                await sellableItemPort.GetSellableItemsByProductReferencesAsync(componentReferences, cancellationToken);
            if (componentsResult.IsFailure)
            {
                return Result.Failure<OrderCheckoutModel>(CommerceErrors.FailedToOperateWithOrderLines);
            }

            foreach (SellableItemEntity component in componentsResult.Value)
            {
                if (!component.ProductType.HasValue)
                {
                    return Result.Failure<OrderCheckoutModel>(CommerceErrors.FailedToOperateWithOrderLines);
                }

                sellablesByReference.TryAdd(
                    new ProductReference(component.ProductType.Value, component.ReferenceID), component);
            }
        }

        foreach ((OrderLineEntity orderLineEntity, BundleEntity bundle) in bundleLines)
        {
            List<OrderLineComponentEntity> components = [];
            foreach (BundleItemEntity item in bundle.Items)
            {
                if (!sellablesByReference.TryGetValue(
                        new ProductReference(item.ProductType, item.ReferenceID), out SellableItemEntity? component))
                {
                    return Result.Failure<OrderCheckoutModel>(CommerceErrors.FailedToOperateWithOrderLines);
                }

                if (!component.IsActive)
                {
                    return Result.Failure<OrderCheckoutModel>(CatalogErrors.SellableItemNotFound);
                }

                // The snapshot must remain meaningful after the catalog item changes or is removed.
                components.Add(new OrderLineComponentEntity
                {
                    OrderLineComponentID = Guid.NewGuid().ToString(),
                    OrderLineID = orderLineEntity.OrderLineID,
                    ReferenceID = item.ReferenceID,
                    ProductNameSnapshot = component.Name,
                    ProductTypeSnapshot = item.ProductType,
                    Quantity = item.Quantity * orderLineEntity.Quantity,
                    AllocatedAmount = Money.Zero(orderLineEntity.UnitPrice.CurrencyCode),
                    Created = DateTimeOffset.UtcNow,
                    LastModified = DateTimeOffset.UtcNow,
                    CreatedBy = currentUserService.UserId,
                    LastModifiedBy = currentUserService.UserId
                });
            }

            orderLineEntity.Components = components;
        }

        foreach (OrderLineEntity orderLineEntity in orderLines)
        {
            orderEntity.AddLine(orderLineEntity);
        }

        CheckoutOrderModel checkoutOrderModel = new CheckoutOrderModel()
        {
            CustomerID = userEntity.CustomerID,
            Order = orderEntity,
            SuccessCallbackUrl = "https://www.vibraheka.com/profile/me",
            CancelCallbackUrl = "https://vibraheka.com/profile/me",
            PaymentMethodsAccepted = ["card", "paypal", "klarna"]
        };

        (bool _, bool paymentFailed, PaymentAttemptEntity? value) =
            await paymentsPort.StartPaymentProcessAsync(checkoutOrderModel, cancellationToken);

        if (paymentFailed)
        {
            return Result.Failure<OrderCheckoutModel>(CommerceErrors.OrderPlacementFailed);
        }

        value.LinkOrder(orderEntity);

        TransactionalWriteBatch batch = new TransactionalWriteBatch(request.dto.IdempotencyKey);
        batch.Add(orderWritePort.CreateOrder(orderEntity));
        batch.AddRange(orderEntity.Lines.Select(orderLineWritePort.CreateOrderLine));
        batch.Add(paymentAttemptWritePort.CreatePaymentAttempt(value));

        return await transactionStore.CommitAsync(batch, cancellationToken).Map(_ => new OrderCheckoutModel()
        {
            CheckoutURL = value.PaymentGatewayCheckoutURL,
            ExpiresAtUTC = value.ExpiresAt
        });
    }

    /// <summary>
    /// Asynchronously retrieves and creates an <see cref="OrderLineEntity"/> based on the provided order line data,
    /// user identifier, and cancellation token.
    /// </summary>
    /// <param name="orderLine">
    ///     The data transfer object containing order line details, such as the sellable item ID.
    /// </param>
    /// <param name="cancellationToken">
    ///     A token to monitor for cancellation requests.
    /// </param>
    /// <returns>
    /// A <see cref="Result{OrderLineEntity}"/> containing the created <see cref="OrderLineEntity"/> if the operation is successful,
    /// or an error if the process fails.
    /// </returns>
    private Task<Result<OrderLineEntity>> GetOrderLineAsync(CreateOrderLineDTO orderLine,
        CancellationToken cancellationToken)
    {
        return sellableItemPort.GetSellableItemByIdAsync(orderLine.SellableItemID, cancellationToken)
            .Ensure(sellableItemFromDynamo => sellableItemFromDynamo.IsActive, CatalogErrors.SellableItemNotFound)
            .BindTry(sellableItemFromDynamo =>
            {
                return sellableItemPricePort.GetSellableItemPriceById(orderLine.SellableItemPriceID, cancellationToken)
                // Inactive prices and prices belonging to another item must never be accepted.
                .Bind(sellablePriceFromDynamo =>
                    sellablePriceFromDynamo.IsActive
                    && sellablePriceFromDynamo.SellableItemID == sellableItemFromDynamo.SellableItemID
                        ? Result.Success(OrderLineEntityFactory.FromSellableInformation(
                            sellableItemFromDynamo, sellablePriceFromDynamo, currentUserService.UserId!))
                        : Result.Failure<OrderLineEntity>(CatalogErrors.SellableItemPriceNotFound));
            });
    }
}
