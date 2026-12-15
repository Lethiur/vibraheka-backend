using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;
using VibraHeka.Application.UnitTests.Catalog.Queries.GetBundles;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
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
        AdminHandler = new AdminGetAllBundlesQueryHandler(BundleRegistryPortMock.Object);
    }

    [Test]
    [DisplayName("Should return both active and inactive bundles directly without querying sellables")]
    public async Task ShouldReturnAllBundlesIncludingInactive()
    {
        // Given: the registry contains both an active and an inactive bundle.
        BundleEntity active = BuildBundle("bundle-active", active: true);
        BundleEntity inactive = BuildBundle("bundle-inactive", active: false);
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([active, inactive]));

        // When: the admin query executes.
        Result<IEnumerable<BundleEntity>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: both active and inactive bundles are returned directly without sellable or pricing lookups.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        List<BundleEntity> bundles = result.Value.ToList();
        Assert.That(bundles, Has.Count.EqualTo(2));
        BundleEntity activeEntity = bundles.Single(item => item.BundleID == active.BundleID);
        BundleEntity inactiveEntity = bundles.Single(item => item.BundleID == inactive.BundleID);
        Assert.That(activeEntity.IsActive, Is.True);
        Assert.That(inactiveEntity.IsActive, Is.False);
        Assert.That(activeEntity.Items, Has.Count.EqualTo(1));

        BundleRegistryPortMock.Verify(port => port.GetAllAsync(CancellationToken.None), Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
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
        Result<IEnumerable<BundleEntity>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: failure is returned without querying sellables.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQueryBundles));
        BundleRegistryPortMock.Verify(port => port.GetAllAsync(CancellationToken.None), Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return bundles even when no sellables are configured because admin listing is decoupled from pricing")]
    public async Task ShouldReturnBundlesWithoutSellableLookup()
    {
        // Given: the registry returns a bundle with items and SellableItemPort is never configured.
        BundleEntity bundle = BuildBundle("bundle-001");
        BundleRegistryPortMock
            .Setup(port => port.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<BundleEntity>>([bundle]));

        // When: the admin query executes.
        Result<IEnumerable<BundleEntity>> result =
            await AdminHandler.Handle(new AdminGetAllBundlesQuery(), CancellationToken.None);

        // Then: the bundle is returned successfully and SellableItemPort is never invoked.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Select(item => item.BundleID), Is.EqualTo(new[] { bundle.BundleID }));
        SellableItemPortMock.VerifyNoOtherCalls();
    }
}
