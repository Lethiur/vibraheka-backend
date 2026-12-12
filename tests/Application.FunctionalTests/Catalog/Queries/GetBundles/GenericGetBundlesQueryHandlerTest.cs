using CSharpFunctionalExtensions;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.FunctionalTests.Catalog.Queries.GetBundles;

public abstract class GenericGetBundlesQueryHandlerTest
{
    protected Mock<IBundleRegistryPort> BundleRegistryPortMock = default!;
    protected Mock<ISellableItemPort> SellableItemPortMock = default!;
    protected GetBundlesQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        BundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        SellableItemPortMock = new Mock<ISellableItemPort>();
        Handler = new GetBundlesQueryHandler(
            BundleRegistryPortMock.Object,
            SellableItemPortMock.Object);
    }

    protected BundleEntity BuildBundle(string id)
    {
        return new BundleEntity
        {
            BundleID = id,
            Name = id,
            IsActive = true,
            Items =
            [
                new BundleItemEntity
                {
                    ReferenceID = $"recording-{id}",
                    ProductType = ProductType.DigitalRecording,
                    Quantity = 1
                }
            ]
        };
    }

    protected SellableItemEntity BuildSellable(string bundleId)
    {
        return new SellableItemEntity
        {
            SellableItemID = $"sellable-{bundleId}",
            ReferenceID = bundleId,
            ProductType = ProductType.Bundle,
            Type = SellableItemType.Bundle,
            Name = bundleId,
            IsActive = true,
            Prices =
            [
                new SellableItemPriceEntity
                {
                    SellableItemPriceID = $"price-{bundleId}",
                    SellableItemID = $"sellable-{bundleId}",
                    Amount = new Money(10m, CurrencyIsoCode.EUR),
                    Kind = PriceKind.OneTime,
                    IsActive = true
                }
            ]
        };
    }
}
