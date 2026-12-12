using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.SellableItemAdapterTest;

[TestFixture]
[Category("Unit")]
public sealed class GetSellableItemsByProductReferencesAsyncTest : GenericSellableItemAdapterTest
{
    [Test]
    [System.ComponentModel.DisplayName("Should preserve products with the same reference ID and different types")]
    public async Task ShouldReturnDistinctTypedProductsWithTheirPrices()
    {
        // Given: two sellables share a reference ID but have distinct product types and prices.
        string sharedReferenceId = "shared-reference-001";
        ProductReference[] requestedReferences =
        [
            new(ProductType.DigitalRecording, sharedReferenceId),
            new(ProductType.Event, sharedReferenceId)
        ];
        SellableItemEntity recording = BuildDefaultSellableItemEntity(sharedReferenceId);
        recording.SellableItemID = "sellable-recording-001";
        recording.ProductType = ProductType.DigitalRecording;
        SellableItemEntity eventProduct = BuildDefaultSellableItemEntity(sharedReferenceId);
        eventProduct.SellableItemID = "sellable-event-001";
        eventProduct.ProductType = ProductType.Event;

        RepositoryMock
            .Setup(repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(requestedReferences)),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([recording, eventProduct]));
        SellableItemPriceEntity recordingPrice = BuildDefaultSellableItemPriceEntity(recording.SellableItemID);
        SellableItemPriceEntity eventPrice = BuildDefaultSellableItemPriceEntity(eventProduct.SellableItemID);
        PriceRepositoryMock
            .Setup(repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids =>
                    ids.SequenceEqual(new[] { recording.SellableItemID, eventProduct.SellableItemID })),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemPriceEntity>>(
                [recordingPrice, eventPrice]));

        // When: both typed references are resolved together.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Adapter.GetSellableItemsByProductReferencesAsync(requestedReferences, CancellationToken.None);

        // Then: each reference resolves to its own sellable and price.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Select(item => item.ProductType),
            Is.EquivalentTo(new ProductType?[] { ProductType.DigitalRecording, ProductType.Event }));
        Assert.That(result.Value.Select(item => item.Prices.Single().SellableItemID),
            Is.EquivalentTo(new[] { recording.SellableItemID, eventProduct.SellableItemID }));
        RepositoryMock.Verify(
            repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.SequenceEqual(requestedReferences)),
                CancellationToken.None),
            Times.Once,
            "Expected one repository lookup with both typed references");
        PriceRepositoryMock.Verify(
            repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids =>
                    ids.SequenceEqual(new[] { recording.SellableItemID, eventProduct.SellableItemID })),
                CancellationToken.None),
            Times.Once,
            "Expected prices to be loaded for both matched sellables");
        RepositoryMock.VerifyNoOtherCalls();
        PriceRepositoryMock.VerifyNoOtherCalls();
    }
}
