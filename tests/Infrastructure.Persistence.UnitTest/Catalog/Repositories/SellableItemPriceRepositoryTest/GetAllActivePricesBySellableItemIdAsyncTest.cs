using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NMoneys;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SellableItemPriceRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetAllActivePricesBySellableItemIdAsyncTest : GenericSellableItemPriceRepositoryTest
{
    [Test]
    [DisplayName("Should return all active prices and exclude inactive prices for the given sellableItemId")]
    public async Task ShouldReturnOnlyActivePricesForSellableItem()
    {
        string sellableItemId = "sellable-item-active-001";
        SellableItemPriceDBModel active15Eur = new()
        {
            SellableItemPriceID = "price-15",
            SellableItemID = sellableItemId,
            Amount = new Money(15m, CurrencyIsoCode.EUR),
            Kind = PriceKind.OneTime,
            IsActive = true
        };
        SellableItemPriceDBModel active44Eur = new()
        {
            SellableItemPriceID = "price-44",
            SellableItemID = sellableItemId,
            Amount = new Money(44m, CurrencyIsoCode.EUR),
            Kind = PriceKind.OneTime,
            IsActive = true
        };
        SellableItemPriceDBModel inactive25Eur = new()
        {
            SellableItemPriceID = "price-25",
            SellableItemID = sellableItemId,
            Amount = new Money(25m, CurrencyIsoCode.EUR),
            Kind = PriceKind.OneTime,
            IsActive = false
        };

        Mock<IAsyncSearch<SellableItemPriceDBModel>> searchMock = new();
        searchMock
            .Setup(x => x.GetRemainingAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([active15Eur, active44Eur, inactive25Eur]);

        ContextMock
            .Setup(x => x.QueryAsync<SellableItemPriceDBModel>(
                sellableItemId,
                It.Is<QueryConfig>(qc => qc.IndexName == "SellableItemID-Index")))
            .Returns(searchMock.Object);

        Result<IEnumerable<SellableItemPriceEntity>> result =
            await Repository.GetAllActivePricesBySellableItemId(sellableItemId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        List<SellableItemPriceEntity> activePrices = result.Value.ToList();
        Assert.That(activePrices, Has.Count.EqualTo(2));
        Assert.That(activePrices.Select(p => p.SellableItemPriceID), Is.EquivalentTo(new[] { "price-15", "price-44" }));
        Assert.That(activePrices.All(p => p.IsActive), Is.True);

        ContextMock.Verify(
            x => x.QueryAsync<SellableItemPriceDBModel>(
                sellableItemId,
                It.Is<QueryConfig>(qc => qc.IndexName == "SellableItemID-Index")),
            Times.Once);
        searchMock.Verify(x => x.GetRemainingAsync(CancellationToken.None), Times.Once);
        ContextMock.VerifyNoOtherCalls();
        searchMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return empty collection when sellable item has no prices")]
    public async Task ShouldReturnEmptyCollectionWhenNoPricesExist()
    {
        string sellableItemId = "sellable-item-empty-001";

        Mock<IAsyncSearch<SellableItemPriceDBModel>> searchMock = new();
        searchMock
            .Setup(x => x.GetRemainingAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        ContextMock
            .Setup(x => x.QueryAsync<SellableItemPriceDBModel>(
                sellableItemId,
                It.Is<QueryConfig>(qc => qc.IndexName == "SellableItemID-Index")))
            .Returns(searchMock.Object);

        Result<IEnumerable<SellableItemPriceEntity>> result =
            await Repository.GetAllActivePricesBySellableItemId(sellableItemId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.Empty);
    }

    [Test]
    [DisplayName("Should return CAT-004 failure when querying DynamoDB throws an unexpected exception")]
    public async Task ShouldReturnCAT004FailureWhenDynamoDbThrows()
    {
        string sellableItemId = "sellable-item-error-001";

        ContextMock
            .Setup(x => x.QueryAsync<SellableItemPriceDBModel>(
                sellableItemId,
                It.IsAny<QueryConfig>()))
            .Throws(new Exception("DynamoDB query failed"));

        Result<IEnumerable<SellableItemPriceEntity>> result =
            await Repository.GetAllActivePricesBySellableItemId(sellableItemId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySellableItemPrice));
    }
}
