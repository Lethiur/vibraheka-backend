using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateBundleCommandHandlerTest
{
    private Mock<IBundleRegistryPort> BundleRegistryPortMock = default!;
    private Mock<ISellableItemPort> SellableItemPortMock = default!;
    private Mock<IProductUpdateWritePort> ProductUpdateWritePortMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateBundleCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        BundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        SellableItemPortMock = new Mock<ISellableItemPort>();
        ProductUpdateWritePortMock = new Mock<IProductUpdateWritePort>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-001");

        Handler = new AdminUpdateBundleCommandHandler(
            BundleRegistryPortMock.Object,
            SellableItemPortMock.Object,
            ProductUpdateWritePortMock.Object,
            CurrentUserServiceMock.Object,
            new Mock<ILogger<AdminUpdateBundleCommandHandler>>().Object);
    }

    [Test]
    [DisplayName("Should update bundle, sync Stripe product, and sync sellable name when name changed")]
    public async Task ShouldUpdateBundleAndSyncStripeAndSellableWhenNameChanged()
    {
        // Given: an existing bundle, active components, and a matching sellable with an external Stripe product.
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new()
        {
            BundleID = bundleId,
            Name = "Old Bundle",
            IsActive = true,
            Items = [new BundleItemEntity { ReferenceID = "old-ref", ProductType = ProductType.Event, Quantity = 1 }]
        };
        SellableItemEntity bundleSellable = new()
        {
            SellableItemID = "sellable-bundle-001",
            ReferenceID = bundleId,
            ExternalProductID = "prod_stripe_bundle_001",
            Name = "Old Bundle",
            IsActive = true
        };

        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.Is<IReadOnlyCollection<string>>(refs => refs.SequenceEqual(new[] { "recording-001" })),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity { ReferenceID = "recording-001", IsActive = true }
            ]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemByReferenceAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(bundleSellable));
        ProductUpdateWritePortMock
            .Setup(port => port.UpdateProductInGatewayAsync(
                "prod_stripe_bundle_001", "New Bundle", "New Bundle", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));
        BundleRegistryPortMock
            .Setup(port => port.UpdateBundleAsync(existing, CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));
        SellableItemPortMock
            .Setup(port => port.UpdateNameAsync(
                "sellable-bundle-001", "New Bundle", "admin-user-001", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        AdminUpdateBundleCommand command = new(
            bundleId,
            "  New Bundle  ",
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 3)]);

        // When: update runs.
        Result<Unit> result = await Handler.Handle(command, CancellationToken.None);

        // Then: Stripe, BundleRepository, and SellableItem are updated with the trimmed name and new items.
        Assert.That(result.IsSuccess, Is.True);
        Assert.That(existing.Name, Is.EqualTo("New Bundle"));
        Assert.That(existing.Items, Has.Count.EqualTo(1));
        Assert.That(existing.Items[0].ReferenceID, Is.EqualTo("recording-001"));
        Assert.That(existing.Items[0].Quantity, Is.EqualTo(3));
        Assert.That(existing.LastModifiedBy, Is.EqualTo("admin-user-001"));
        ProductUpdateWritePortMock.Verify(
            port => port.UpdateProductInGatewayAsync(
                "prod_stripe_bundle_001", "New Bundle", "New Bundle", CancellationToken.None),
            Times.Once);
        BundleRegistryPortMock.Verify(port => port.UpdateBundleAsync(existing, CancellationToken.None), Times.Once);
        SellableItemPortMock.Verify(
            port => port.UpdateNameAsync("sellable-bundle-001", "New Bundle", "admin-user-001", CancellationToken.None),
            Times.Once);
    }

    [Test]
    [DisplayName("Should update bundle components without syncing Stripe or sellable name when name is unchanged")]
    public async Task ShouldSkipGatewaySyncWhenNameUnchanged()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new()
        {
            BundleID = bundleId,
            Name = "Same Bundle",
            IsActive = false,
            Items = []
        };

        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity { ReferenceID = "event-001", IsActive = true }
            ]));
        BundleRegistryPortMock
            .Setup(port => port.UpdateBundleAsync(existing, CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "Same Bundle",
                [new CreateBundleComponentCommand("event-001", ProductType.Event, 2)]),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
        SellableItemPortMock.Verify(
            port => port.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        BundleRegistryPortMock.Verify(port => port.UpdateBundleAsync(existing, CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should return CAT-018 when bundle does not exist")]
    public async Task ShouldReturnBundleNotFoundWhenMissing()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<BundleEntity>(CatalogErrors.BundleNotFound));

        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "Updated",
                [new CreateBundleComponentCommand("event-001", ProductType.Event, 1)]),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound));
        SellableItemPortMock.VerifyNoOtherCalls();
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-001 when any updated component is inactive")]
    public async Task ShouldReturnSellableItemNotFoundWhenComponentInactive()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new BundleEntity { BundleID = bundleId, Name = "Old" }));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity { ReferenceID = "event-001", IsActive = false }
            ]));

        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "New Name",
                [new CreateBundleComponentCommand("event-001", ProductType.Event, 1)]),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        ProductUpdateWritePortMock.VerifyNoOtherCalls();
        BundleRegistryPortMock.Verify(port => port.UpdateBundleAsync(It.IsAny<BundleEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should stop before updating DynamoDB if Stripe gateway product sync fails")]
    public async Task ShouldStopWhenGatewaySyncFails()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new BundleEntity { BundleID = bundleId, Name = "Old" }));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity { ReferenceID = "event-001", IsActive = true }
            ]));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemByReferenceAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "sellable-001",
                ReferenceID = bundleId,
                ExternalProductID = "prod_stripe_001",
                IsActive = true
            }));
        ProductUpdateWritePortMock
            .Setup(port => port.UpdateProductInGatewayAsync(
                "prod_stripe_001", "New", "New", CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.FailedToUpdateProduct));

        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "New",
                [new CreateBundleComponentCommand("event-001", ProductType.Event, 1)]),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct));
        BundleRegistryPortMock.Verify(port => port.UpdateBundleAsync(It.IsAny<BundleEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
