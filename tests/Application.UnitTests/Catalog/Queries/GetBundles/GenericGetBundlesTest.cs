using CSharpFunctionalExtensions;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.Queries.GetBundles;

public abstract class GenericGetBundlesTest
{
    protected Mock<IBundleRegistryPort> BundleRegistryPortMock = default!;
    protected Mock<ISellableItemPort> SellableItemPortMock = default!;
    protected GetBundlesQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        BundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        SellableItemPortMock = new Mock<ISellableItemPort>();
        Handler = new GetBundlesQueryHandler(BundleRegistryPortMock.Object, SellableItemPortMock.Object);
    }

    protected BundleEntity BuildBundle(string id, bool active = true)
    {
        return new BundleEntity
        {
            BundleID = id,
            Name = "Starter bundle",
            Description = "Starter bundle description",
            IsActive = active,
            Items =
            [
                new BundleItemEntity
                {
                    ReferenceID = "recording-001",
                    ProductType = ProductType.DigitalRecording,
                    Quantity = 2
                }
            ]
        };
    }

    protected SellableItemEntity BuildSellable(string id)
    {
        return new SellableItemEntity
        {
            SellableItemID = "sellable-" + id,
            ReferenceID = id,
            ProductType = ProductType.Bundle,
            Type = SellableItemType.Bundle,
            Name = "Starter bundle",
            IsActive = true,
            Prices =
            [
                new SellableItemPriceEntity
                {
                    SellableItemPriceID = "price-" + id,
                    SellableItemID = "sellable-" + id,
                    Amount = new Money(12m, CurrencyIsoCode.EUR),
                    Kind = PriceKind.OneTime
                }
            ]
        };
    }

    protected SellableItemEntity BuildSellableWithActiveAndInactivePrices(string id)
    {
        SellableItemEntity sellable = BuildSellable(id);
        sellable.Prices[0].SellableItemPriceID = $"price-{id}-active";
        sellable.Prices[0].IsActive = true;
        sellable.Prices.Add(new SellableItemPriceEntity
        {
            SellableItemPriceID = $"price-{id}-inactive",
            SellableItemID = $"sellable-{id}",
            Amount = new Money(12m, CurrencyIsoCode.EUR),
            Kind = PriceKind.OneTime,
            IsActive = false
        });
        return sellable;
    }
}
