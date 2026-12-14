using System.ComponentModel;
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Repositories.SellableItemRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetByReferenceIdsAsyncTest : GenericSellableItemRepositoryTest
{
    [Test]
    [DisplayName("Should return an empty collection without querying DynamoDB for empty references")]
    public async Task ShouldReturnEmptyCollectionWhenReferencesAreEmpty()
    {
        // Given: no reference IDs are requested.
        IReadOnlyCollection<string> references = [];

        // When: the repository performs the bulk lookup.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Repository.GetByReferenceIdsAsync(references, CancellationToken.None);

        // Then: no DynamoDB query is executed.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Is.Empty, "Expected no entities for an empty request");
        DynamoDbClientMock.VerifyNoOtherCalls();
        ContextMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should query ReferenceID-Index per distinct reference, skip missing records, and preserve colliding ProductTypes")]
    public async Task ShouldQueryIndexPerDistinctReferenceAndPreserveCollidingTypes()
    {
        // Given: duplicate reference IDs, one reference with multiple ProductTypes, and one missing reference.
        IReadOnlyCollection<string> references = ["shared-ref", "shared-ref", "missing-ref"];
        SellableItemDBModel recordingModel = new()
        {
            SellableItemID = "sellable-rec",
            ReferenceID = "shared-ref",
            ProductType = ProductType.DigitalRecording,
            Type = SellableItemType.Product,
            Name = "Recording",
            IsActive = true
        };
        SellableItemDBModel eventModel = new()
        {
            SellableItemID = "sellable-evt",
            ReferenceID = "shared-ref",
            ProductType = ProductType.Event,
            Type = SellableItemType.Product,
            Name = "Event",
            IsActive = true
        };

        Mock<IAsyncSearch<SellableItemDBModel>> sharedSearchMock = new();
        sharedSearchMock
            .Setup(search => search.GetRemainingAsync(CancellationToken.None))
            .ReturnsAsync([recordingModel, eventModel]);

        Mock<IAsyncSearch<SellableItemDBModel>> missingSearchMock = new();
        missingSearchMock
            .Setup(search => search.GetRemainingAsync(CancellationToken.None))
            .ReturnsAsync([]);

        ContextMock
            .Setup(context => context.QueryAsync<SellableItemDBModel>(
                "shared-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")))
            .Returns(sharedSearchMock.Object);
        ContextMock
            .Setup(context => context.QueryAsync<SellableItemDBModel>(
                "missing-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")))
            .Returns(missingSearchMock.Object);

        // When: the repository performs the bulk lookup.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Repository.GetByReferenceIdsAsync(references, CancellationToken.None);

        // Then: each distinct reference is queried once on ReferenceID-Index and both matching items are returned.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Has.Count.EqualTo(2));
        Assert.That(result.Value.Select(item => (item.SellableItemID, item.ProductType)),
            Is.EquivalentTo(new[]
            {
                ("sellable-rec", (ProductType?)ProductType.DigitalRecording),
                ("sellable-evt", (ProductType?)ProductType.Event)
            }));

        ContextMock.Verify(
            context => context.QueryAsync<SellableItemDBModel>(
                "shared-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")),
            Times.Once);
        ContextMock.Verify(
            context => context.QueryAsync<SellableItemDBModel>(
                "missing-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")),
            Times.Once);
        sharedSearchMock.Verify(search => search.GetRemainingAsync(CancellationToken.None), Times.Once);
        missingSearchMock.Verify(search => search.GetRemainingAsync(CancellationToken.None), Times.Once);
        ContextMock.VerifyNoOtherCalls();
        sharedSearchMock.VerifyNoOtherCalls();
        missingSearchMock.VerifyNoOtherCalls();
        DynamoDbClientMock.VerifyNoOtherCalls();
        LoggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("missing-ref")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Test]
    [DisplayName("Should return CAT-003 when an unexpected DynamoDB error occurs during indexed lookup")]
    public async Task ShouldReturnCat003WhenDynamoDbThrowsException()
    {
        // Given: querying ReferenceID-Index throws an unexpected exception.
        ContextMock
            .Setup(context => context.QueryAsync<SellableItemDBModel>(
                "broken-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")))
            .Throws(new Exception("DynamoDB failure"));

        // When: the repository performs the bulk lookup.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Repository.GetByReferenceIdsAsync(["broken-ref"], CancellationToken.None);

        // Then: the unexpected failure maps to CAT-003.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySellableItem));
        ContextMock.Verify(
            context => context.QueryAsync<SellableItemDBModel>(
                "broken-ref",
                It.Is<QueryConfig>(qc => qc.IndexName == "ReferenceID-Index")),
            Times.Once);
        ContextMock.VerifyNoOtherCalls();
        DynamoDbClientMock.VerifyNoOtherCalls();
    }
}
