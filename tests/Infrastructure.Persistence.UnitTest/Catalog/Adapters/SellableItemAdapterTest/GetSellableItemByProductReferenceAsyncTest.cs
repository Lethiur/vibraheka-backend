using System.ComponentModel;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.SellableItemAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetSellableItemByProductReferenceAsyncTest : GenericSellableItemAdapterTest
{
    [Test]
    [DisplayName("Should resolve single matching SellableItemEntity without querying prices")]
    public async Task ShouldResolveMatchingSellableWithoutLoadingPrices()
    {
        // Given: repository returns a single sellable matching the requested typed reference.
        ProductReference productReference = new(ProductType.Bundle, "bundle-001");
        SellableItemEntity expected = BuildDefaultSellableItemEntity("bundle-001");
        expected.ProductType = ProductType.Bundle;
        expected.SellableItemID = "sellable-bundle-001";

        RepositoryMock
            .Setup(repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[] { productReference })),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([expected]));

        // When: retrieving the sellable by typed product reference.
        Result<SellableItemEntity> result =
            await Adapter.GetSellableItemByProductReferenceAsync(productReference, CancellationToken.None);

        // Then: the sellable is returned and PriceRepositoryMock is never called.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.SameAs(expected));
        RepositoryMock.Verify(
            repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[] { productReference })),
                CancellationToken.None),
            Times.Once);
        RepositoryMock.VerifyNoOtherCalls();
        PriceRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-001 when no matching sellable is found without querying prices")]
    public async Task ShouldReturnNotFoundWhenNoMatchingSellableExists()
    {
        // Given: repository returns no matching sellable for the requested typed reference.
        ProductReference productReference = new(ProductType.Bundle, "missing-bundle");
        SellableItemEntity differentType = BuildDefaultSellableItemEntity("missing-bundle");
        differentType.ProductType = ProductType.Event;

        RepositoryMock
            .Setup(repository => repository.GetByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>([differentType]));

        // When: retrieving the sellable by typed product reference.
        Result<SellableItemEntity> result =
            await Adapter.GetSellableItemByProductReferenceAsync(productReference, CancellationToken.None);

        // Then: CAT-001 is returned without querying prices and a warning is logged.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        LoggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("missing-bundle")),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
        RepositoryMock.Verify(
            repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[] { productReference })),
                CancellationToken.None),
            Times.Once);
        RepositoryMock.VerifyNoOtherCalls();
        PriceRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate repository failure without querying prices")]
    public async Task ShouldPropagateRepositoryFailureWithoutLoadingPrices()
    {
        // Given: repository lookup fails.
        ProductReference productReference = new(ProductType.Bundle, "bundle-001");
        RepositoryMock
            .Setup(repository => repository.GetByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                CatalogErrors.FailedToQuerySellableItem));

        // When: retrieving the sellable by typed product reference.
        Result<SellableItemEntity> result =
            await Adapter.GetSellableItemByProductReferenceAsync(productReference, CancellationToken.None);

        // Then: the repository error is propagated without querying prices.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySellableItem));
        RepositoryMock.Verify(
            repository => repository.GetByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(refs =>
                    refs.SequenceEqual(new[] { productReference })),
                CancellationToken.None),
            Times.Once);
        RepositoryMock.VerifyNoOtherCalls();
        PriceRepositoryMock.VerifyNoOtherCalls();
    }
}
