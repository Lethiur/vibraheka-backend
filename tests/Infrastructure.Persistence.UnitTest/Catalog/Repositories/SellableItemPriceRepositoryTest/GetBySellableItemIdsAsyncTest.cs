using System.ComponentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SellableItemPriceRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetBySellableItemIdsAsyncTest : GenericSellableItemPriceRepositoryTest
{
    [Test]
    [DisplayName("Should return an empty collection without scanning for empty sellable IDs")]
    public async Task ShouldReturnEmptyCollectionWhenSellableIdsAreEmpty()
    {
        // Given: no sellable IDs are requested.
        IReadOnlyCollection<string> sellableItemIds = [];

        // When: the repository performs the bulk price lookup.
        Result<IReadOnlyCollection<SellableItemPriceEntity>> result =
            await Repository.GetBySellableItemIdsAsync(sellableItemIds, CancellationToken.None);

        // Then: no DynamoDB scan is needed.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Is.Empty, "Expected no prices for an empty request");
        DynamoDbClientMock.VerifyNoOtherCalls();
        ContextMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should bound bulk price scans and follow a paginated response")]
    public async Task ShouldBoundScanCallsAndFollowPagination()
    {
        // Given: 51 IDs, which require two filter chunks, and one chunk spans two pages.
        List<string> sellableItemIds = Enumerable.Range(1, 51)
            .Select(index => $"sellable-{index}")
            .ToList();
        ContextMock
            .Setup(context => context.GetTargetTable<SellableItemPriceDBModel>())
            .Returns(BuildFakeTable());
        DynamoDbClientMock
            .SetupSequence(client => client.ScanAsync(It.IsAny<ScanRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScanResponse
            {
                Items = [],
                LastEvaluatedKey = new Dictionary<string, AttributeValue>
                {
                    ["SellableItemPriceID"] = new AttributeValue { S = "continue" }
                }
            })
            .ReturnsAsync(new ScanResponse { Items = [] })
            .ReturnsAsync(new ScanResponse { Items = [] });

        // When: prices are loaded in bulk.
        Result<IReadOnlyCollection<SellableItemPriceEntity>> result =
            await Repository.GetBySellableItemIdsAsync(sellableItemIds, CancellationToken.None);

        // Then: exactly the expected chunk and pagination calls are made.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        DynamoDbClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.FilterExpression!.Contains("SellableItemID IN")),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Exactly(3),
            "Expected two chunks plus one additional paginated request");
        ContextMock.Verify(
            context => context.GetTargetTable<SellableItemPriceDBModel>(),
            Times.Exactly(3),
            "Expected one table resolution per scan request");
        ContextMock.VerifyNoOtherCalls();
    }
}
