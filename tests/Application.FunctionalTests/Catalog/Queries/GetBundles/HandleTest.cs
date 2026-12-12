using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.FunctionalTests.Catalog.Queries.GetBundles;

[TestFixture]
[Category("Functional")]
public sealed class HandleTest : GenericGetBundlesQueryHandlerTest
{
    [Test]
    [DisplayName("Should compose bulk sellables and preserve the registry order")]
    public async Task ShouldComposeBulkSellablesAndPreserveRegistryOrder()
    {
        // Given: active bundles are returned in a defined order while persistence returns sellables reversed.
        BundleEntity first = BuildBundle("bundle-functional-first");
        BundleEntity second = BuildBundle("bundle-functional-second");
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

        // When: the functional handler path is executed.
        Result<IReadOnlyCollection<BundleCatalogResponse>> result =
            await Handler.Handle(new GetBundlesQuery(), CancellationToken.None);

        // Then: the response order and price association are stable.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Select(item => item.Id),
            Is.EqualTo([first.BundleID, second.BundleID]),
            "Expected the registry order to be preserved");
        Assert.That(result.Value.All(item => item.Prices.Count == 1), Is.True,
            "Expected each bundle to retain its associated price");
        Assert.That(result.Value.All(item => item.IsActive), Is.True,
            "Expected all public catalog bundles to be active");
        BundleRegistryPortMock.Verify(
            port => port.GetAllAsync(CancellationToken.None),
            Times.Once,
            "Expected GetAllAsync to be called once without cancellation");
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.Count == 2 &&
                    ids.ElementAt(0) == new ProductReference(ProductType.Bundle, "bundle-functional-first") &&
                    ids.ElementAt(1) == new ProductReference(ProductType.Bundle, "bundle-functional-second")),
                CancellationToken.None),
            Times.Once,
            "Expected bulk sellables lookup once with the registry order");
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
    }
}
