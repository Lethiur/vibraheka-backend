using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Queries.GetBundles;

[TestFixture]
[Category("Unit")]
public sealed class GetBundlesQueryHandlerTest : GenericGetBundlesTest
{
    [Test]
    [DisplayName("Should return active bundles with their prices and components")]
    public async Task ShouldReturnActiveBundlesWithPricesAndComponents()
    {
        // Given: the registry contains one active and one inactive bundle.
        BundleEntity active = BuildBundle("bundle-001");
        BundleEntity inactive = BuildBundle("bundle-002", false);
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([active, inactive]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 1 &&
                    ids.First() == new ProductReference(ProductType.Bundle, active.BundleID)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                BuildSellableWithActiveAndInactivePrices(active.BundleID)
            ]));

        // When: the public bundle query is handled.
        Result<IReadOnlyCollection<CatalogBundle>> result =
            await Handler.Handle(new GetBundlesQuery(), CancellationToken.None);

        // Then: only the active aggregate is composed and its nested data is preserved.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Has.Count.EqualTo(1), $"Expected one active bundle but got {result.Value.Count}");
        CatalogBundle entry = result.Value.Single();
        Assert.That(entry.Bundle.BundleID, Is.EqualTo(active.BundleID));
        Assert.That(entry.Bundle.Description, Is.EqualTo(active.Description),
            "Expected public bundle description to match the bundle entity");
        Assert.That(entry.Bundle.IsActive, Is.True, "Expected public bundle to be marked active");
        Assert.That(entry.SellableItem.Prices, Has.Count.EqualTo(1), "Expected one bundle price");
        Assert.That(entry.SellableItem.Prices.Single().SellableItemPriceID, Is.EqualTo("price-bundle-001-active"),
            "Expected inactive prices to be excluded from the public catalog");
        Assert.That(entry.Bundle.Items.Single().Quantity, Is.EqualTo(2),
            "Expected the component quantity to be returned");
        BundleRegistryPortMock.Verify(
            port => port.GetAllAsync(
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected the bundle registry to be queried once");
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 1 &&
                    ids.First() == new ProductReference(ProductType.Bundle, active.BundleID)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one bulk sellable lookup for the active bundle in registry order");
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should preserve active bundle order when bulk sellables are returned in another order")]
    public async Task ShouldPreserveActiveBundleOrderWhenBulkSellablesAreUnordered()
    {
        // Given: the registry order differs from the order returned by the bulk port.
        BundleEntity first = BuildBundle("bundle-first");
        BundleEntity second = BuildBundle("bundle-second");
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([first, second]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 2 &&
                    ids.First() == new ProductReference(ProductType.Bundle, first.BundleID) &&
                    ids.Last() == new ProductReference(ProductType.Bundle, second.BundleID)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
                [BuildSellable(second.BundleID), BuildSellable(first.BundleID)]));

        // When: the catalog query is handled.
        Result<IReadOnlyCollection<CatalogBundle>> result =
            await Handler.Handle(new GetBundlesQuery(), CancellationToken.None);

        // Then: response order follows bundles, not persistence return order.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Select(item => item.Bundle.BundleID), Is.EqualTo([first.BundleID, second.BundleID]),
            "Expected the original active bundle order to be preserved");
        BundleRegistryPortMock.Verify(
            port => port.GetAllAsync(
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected the bundle registry to be queried once");
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 2 &&
                    ids.ElementAt(0) == new ProductReference(ProductType.Bundle, first.BundleID) &&
                    ids.ElementAt(1) == new ProductReference(ProductType.Bundle, second.BundleID)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one bulk sellable lookup preserving the active bundle order");
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return catalog error when the bulk sellable port reports a missing sellable")]
    public async Task ShouldReturnCatalogErrorWhenBulkSellableIsMissing()
    {
        // Given: an active bundle has no corresponding sellable item.
        BundleEntity bundle = BuildBundle("bundle-missing");
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([bundle]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 1 &&
                    ids.First() == new ProductReference(ProductType.Bundle, bundle.BundleID)),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                CatalogErrors.SellableItemNotFound));

        // When: the public bundle query is handled.
        Result<IReadOnlyCollection<CatalogBundle>> result =
            await Handler.Handle(new GetBundlesQuery(), CancellationToken.None);

        // Then: the application exposes its stable catalog error.
        Assert.That(result.IsFailure, Is.True, "Expected missing sellable to fail the catalog query");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        BundleRegistryPortMock.Verify(
            port => port.GetAllAsync(
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected the bundle registry to be queried once");
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 1 &&
                    ids.First() == new ProductReference(ProductType.Bundle, bundle.BundleID)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once,
            "Expected one bulk sellable lookup for the missing active bundle");
        SellableItemPortMock.VerifyNoOtherCalls();
    }
}
