using System.ComponentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SellableItemRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetByReferenceIdsAsyncTest : GenericSellableItemRepositoryTest
{
    [Test]
    [DisplayName("Should return an empty collection without scanning for empty references")]
    public async Task ShouldReturnEmptyCollectionWhenReferencesAreEmpty()
    {
        // Given: no reference IDs are requested.
        IReadOnlyCollection<string> references = [];

        // When: the repository performs the bulk lookup.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Repository.GetByReferenceIdsAsync(references, CancellationToken.None);

        // Then: no DynamoDB scan is needed.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Is.Empty, "Expected no entities for an empty request");
        DynamoDbClientMock.VerifyNoOtherCalls();
        ContextMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should execute one scan per reference chunk and continue pagination")]
    public async Task ShouldBoundScanCallsAndFollowPagination()
    {
        // Given: more than the repository's filter batch size of references.
        List<string> references = Enumerable.Range(1, 51)
            .Select(index => $"reference-{index}")
            .ToList();
        ContextMock
            .Setup(context => context.GetTargetTable<SellableItemDBModel>())
            .Returns(BuildFakeTable());
        ContextMock
            .Setup(context => context.FromDocument<SellableItemDBModel>(It.IsAny<Amazon.DynamoDBv2.DocumentModel.Document>()))
            .Returns(new SellableItemDBModel
            {
                SellableItemID = "sellable-001",
                ReferenceID = references[0],
                IsActive = true
            });
        DynamoDbClientMock
            .SetupSequence(client => client.ScanAsync(It.IsAny<ScanRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ScanResponse
            {
                Items = [],
                LastEvaluatedKey = new Dictionary<string, AttributeValue>
                {
                    ["SellableItemID"] = new AttributeValue { S = "continue" }
                }
            })
            .ReturnsAsync(new ScanResponse { Items = [] })
            .ReturnsAsync(new ScanResponse { Items = [] });

        // When: the repository performs the bulk lookup.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Repository.GetByReferenceIdsAsync(references, CancellationToken.None);

        // Then: 51 references require two chunks and the first chunk follows its page.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        DynamoDbClientMock.Verify(
            client => client.ScanAsync(
                It.Is<ScanRequest>(request => request.FilterExpression!.Contains("ReferenceID IN")),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Exactly(3),
            "Expected two filter chunks plus one additional paginated request");
        ContextMock.Verify(
            context => context.GetTargetTable<SellableItemDBModel>(),
            Times.Exactly(3),
            "Expected one table resolution per scan request");
        ContextMock.VerifyNoOtherCalls();
    }
}
