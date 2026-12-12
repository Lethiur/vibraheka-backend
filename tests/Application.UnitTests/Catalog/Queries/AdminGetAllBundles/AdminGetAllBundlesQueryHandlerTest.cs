using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;
using VibraHeka.Application.UnitTests.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Queries.AdminGetAllBundles;

[TestFixture]
[Category("Unit")]
public sealed class AdminGetAllBundlesQueryHandlerTest : GenericGetBundlesTest
{
    private AdminGetAllBundlesQueryHandler AdminHandler = default!;

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();
        AdminHandler = new AdminGetAllBundlesQueryHandler(
            BundleRegistryPortMock.Object,
            SellableItemPortMock.Object);
    }

    [Test]
    [DisplayName("Should return both active and inactive bundles with IsActive and active prices")]
    public async Task ShouldReturnAllBundlesIncludingInactive()
    {
        // Given: the registry contains both an active and an inactive bundle.
        BundleEntity active = BuildBundle("bundle-active", active: true);
        BundleEntity inactive = BuildBundle("bundle-inactive", active: false);
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([active, inactive]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(ids =>
                    ids.SequenceEqual(new[]
                    {
                        new ProductReference(ProductType.Bundle, active.BundleID),
                        new ProductReference(ProductType.Bundle, inactive.BundleID)
                    })),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                BuildSellableWithActiveAndInactivePrices(active.BundleID),
                BuildSellableWithActiveAndInactivePrices(inactive.BundleID)
            ]));

        // When: the admin query executes.
        Result<IReadOnlyCollection<BundleCatalogResponse>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: both active and inactive bundles are returned with accurate IsActive and active prices.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Has.Count.EqualTo(2));
        BundleCatalogResponse activeDto = result.Value.Single(item => item.Id == active.BundleID);
        BundleCatalogResponse inactiveDto = result.Value.Single(item => item.Id == inactive.BundleID);
        Assert.That(activeDto.IsActive, Is.True);
        Assert.That(inactiveDto.IsActive, Is.False);
        Assert.That(activeDto.Prices, Has.Count.EqualTo(1));
        Assert.That(inactiveDto.Prices, Has.Count.EqualTo(1));
    }

    [Test]
    [DisplayName("Should propagate error when BundleRegistryPort fails")]
    public async Task ShouldPropagateErrorWhenRegistryFails()
    {
        // Given: the registry fails to list bundles.
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IEnumerable<BundleEntity>>(CatalogErrors.FailedToQueryBundles));

        // When: the admin query executes.
        Result<IReadOnlyCollection<BundleCatalogResponse>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: failure is returned without querying sellables.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQueryBundles));
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate error when SellableItemPort fails")]
    public async Task ShouldPropagateErrorWhenSellableLookupFails()
    {
        // Given: the registry returns bundles but sellable lookup fails.
        BundleEntity bundle = BuildBundle("bundle-001");
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([bundle]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>(CatalogErrors.SellableItemNotFound));

        // When: the admin query executes.
        Result<IReadOnlyCollection<BundleCatalogResponse>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: the sellable error is propagated.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
    }
}
