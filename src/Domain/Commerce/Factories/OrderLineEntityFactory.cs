using NMoneys;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Commerce.Entities;

namespace VibraHeka.Domain.Commerce.Factories;

public static class OrderLineEntityFactory
{
    public static OrderLineEntity FromSellableInformation(SellableItemEntity sellableItem,
        SellableItemPriceEntity sellableItemPrice, string userID)
    {
        return new OrderLineEntity()
        {
            SellableItemID = sellableItem.SellableItemID,
            ReferenceID = sellableItem.ReferenceID,
            NameSnapshot = sellableItem.Name,
            Total = sellableItemPrice.Amount,
            UnitPrice = sellableItemPrice.Amount,
            Type = sellableItem.Type,
            OrderLineID = Guid.NewGuid().ToString(),
            // Zero-valued adjustments must use the price currency so later arithmetic remains valid.
            DiscountAmount = Money.Zero(sellableItemPrice.Amount.CurrencyCode),
            PaymentGatewayPriceIDSnapshot = sellableItemPrice.ExternalPriceID,
            PaymentGatewayProductIDSnapshot = sellableItemPrice.ExternalProductID,
            TaxAmount = Money.Zero(sellableItemPrice.Amount.CurrencyCode),
            SellablePriceID = sellableItemPrice.SellableItemPriceID,
            Created = DateTimeOffset.UtcNow,
            LastModified = DateTimeOffset.UtcNow,
            CreatedBy = userID,
            LastModifiedBy = userID,
        };
    }

}
