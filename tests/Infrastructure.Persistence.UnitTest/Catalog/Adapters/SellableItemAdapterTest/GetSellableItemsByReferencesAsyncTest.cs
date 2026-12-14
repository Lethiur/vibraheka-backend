using System.ComponentModel;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.SellableItemAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetSellableItemsByReferencesAsyncTest : GenericSellableItemAdapterTest
{
    [Test]
    [DisplayName("Should return an empty collection without querying prices for empty references")]
    public async Task ShouldReturnEmptyCollectionWhenReferencesAreEmpty()
    {
        // Given: the catalog request contains no references.
        IReadOnlyCollection<string> references = [];

        RepositoryMock
            .Setup(repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 0),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([]));
        PriceRepositoryMock
            .Setup(repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 0),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemPriceEntity>>([]));

        // When: bulk sellables are requested.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Adapter.GetSellableItemsByReferencesAsync(references, CancellationToken.None);

        // Then: the empty result is successful and no price lookup is needed.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Is.Empty, "Expected no sellables for an empty reference set");
        RepositoryMock.Verify(
            repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 0),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never,
            "An empty sellable request must not query the repository");
        PriceRepositoryMock.Verify(
            repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.Count == 0),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Never,
            "An empty sellable request must not issue a price lookup");
        PriceRepositoryMock.VerifyNoOtherCalls();
        RepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should honor cancellation before reading repositories for empty references")]
    public void ShouldHonorCancellationWhenReferencesAreEmpty()
    {
        // Given: an empty request whose cancellation token is already canceled.
        CancellationToken cancellationToken = new(canceled: true);

        // When / Then: cancellation is observed before either repository can be called.
        Assert.That(
            async () => await Adapter.GetSellableItemsByReferencesAsync([], cancellationToken),
            Throws.TypeOf<OperationCanceledException>(),
            "Expected the canceled token to stop the empty bulk request");
        RepositoryMock.VerifyNoOtherCalls();
        PriceRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should associate each bulk price with its sellable")]
    public async Task ShouldAssociatePricesWithSellables()
    {
        // Given: two sellables and prices returned independently by persistence.
        SellableItemEntity first = BuildDefaultSellableItemEntity("bundle-first");
        first.SellableItemID = "sellable-first";
        SellableItemEntity second = BuildDefaultSellableItemEntity("bundle-second");
        second.SellableItemID = "sellable-second";
        SellableItemPriceEntity firstPrice = BuildDefaultSellableItemPriceEntity(first.SellableItemID);
        SellableItemPriceEntity secondPrice = BuildDefaultSellableItemPriceEntity(second.SellableItemID);
        IReadOnlyCollection<string> references = [first.ReferenceID, second.ReferenceID];
        IReadOnlyCollection<string> sellableItemIds = [first.SellableItemID, second.SellableItemID];

        RepositoryMock
            .Setup(repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(references)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([first, second]));
        PriceRepositoryMock
            .Setup(repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(sellableItemIds)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemPriceEntity>>(
                [secondPrice, firstPrice]));

        // When: the adapter composes the bulk result.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Adapter.GetSellableItemsByReferencesAsync(references, CancellationToken.None);

        // Then: prices are attached by sellable ID, regardless of price return order.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(first.Prices.Single().SellableItemID, Is.EqualTo(first.SellableItemID),
            "Expected the first price to remain associated with the first sellable");
        Assert.That(second.Prices.Single().SellableItemID, Is.EqualTo(second.SellableItemID),
            "Expected the second price to remain associated with the second sellable");
        RepositoryMock.Verify(
            repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(references)),
                CancellationToken.None),
            Times.Once,
            "Expected one ordered bulk sellable lookup");
        PriceRepositoryMock.Verify(
            repository => repository.GetBySellableItemIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(sellableItemIds)),
                CancellationToken.None),
            Times.Once,
            "Expected one ordered bulk price lookup");
        PriceRepositoryMock.VerifyNoOtherCalls();
        RepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should fail when a requested reference has no sellable")]
    public async Task ShouldFailWhenRequestedReferenceIsMissing()
    {
        // Given: persistence returns only part of the requested reference set.
        IReadOnlyCollection<string> references = ["bundle-present", "bundle-missing"];
        SellableItemEntity present = BuildDefaultSellableItemEntity(references.First());
        RepositoryMock
            .Setup(repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(references)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([present]));

        // When: bulk sellables are requested.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await Adapter.GetSellableItemsByReferencesAsync(references, CancellationToken.None);

        // Then: missing references fail before prices are queried.
        Assert.That(result.IsFailure, Is.True, "Expected a missing sellable to fail the bulk operation");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        RepositoryMock.Verify(
            repository => repository.GetByReferenceIdsAsync(
                It.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(references)),
                CancellationToken.None),
            Times.Once,
            "Expected one lookup for the requested references");
        PriceRepositoryMock.VerifyNoOtherCalls();
        RepositoryMock.VerifyNoOtherCalls();
        LoggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("bundle-missing")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}
