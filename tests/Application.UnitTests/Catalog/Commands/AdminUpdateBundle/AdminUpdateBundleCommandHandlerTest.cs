using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateBundleCommandHandlerTest
{
    private Mock<IBundleRegistryPort> BundleRegistryPortMock = default!;
    private Mock<IBundleWritePort> BundleWritePortMock = default!;
    private Mock<ISellableItemPort> SellableItemPortMock = default!;
    private Mock<ICatalogProductSyncService> CatalogProductSyncServiceMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateBundleCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        BundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        BundleWritePortMock = new Mock<IBundleWritePort>();
        SellableItemPortMock = new Mock<ISellableItemPort>();
        CatalogProductSyncServiceMock = new Mock<ICatalogProductSyncService>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-001");

        Handler = new AdminUpdateBundleCommandHandler(
            BundleRegistryPortMock.Object,
            BundleWritePortMock.Object,
            SellableItemPortMock.Object,
            CatalogProductSyncServiceMock.Object,
            CurrentUserServiceMock.Object,
            Mock.Of<ILogger<AdminUpdateBundleCommandHandler>>());
    }

    [Test]
    [DisplayName("Should coordinate a bundle update with typed component references")]
    public async Task ShouldCoordinateBundleUpdateWithTypedComponentReferences()
    {
        // Given: an existing bundle and active components with typed identities.
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new()
        {
            BundleID = bundleId,
            Name = "Old bundle",
            Description = "Previous description"
        };
        ProductReference[] componentReferences =
        [
            new(ProductType.DigitalRecording, "shared-id"),
            new(ProductType.Event, "shared-id")
        ];
        SellableItemEntity[] components =
        [
            new() { ProductType = ProductType.DigitalRecording, ReferenceID = "shared-id", IsActive = true },
            new() { ProductType = ProductType.Event, ReferenceID = "shared-id", IsActive = true }
        ];
        Mock<ITransactionalWriteOperation> writeOperationMock = new();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.Is<IReadOnlyCollection<ProductReference>>(references =>
                    references.Count == 2 && references.All(componentReferences.Contains)),
                CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(components));
        BundleWritePortMock
            .Setup(port => port.UpdateBundle(existing))
            .Returns(writeOperationMock.Object);
        CatalogProductSyncServiceMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: both products use the same reference ID but different product types.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "  New bundle  ",
                [
                    new CreateBundleComponentCommand("shared-id", ProductType.DigitalRecording, 2),
                    new CreateBundleComponentCommand("shared-id", ProductType.Event, 1)
                ]),
            CancellationToken.None);

        // Then: validation and the coordinated update preserve each product type independently.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(existing.Name, Is.EqualTo("New bundle"),
            $"Expected trimmed name but got '{existing.Name}'");
        Assert.That(existing.Description, Is.EqualTo("New bundle"),
            $"Expected bundle description to match its name but got '{existing.Description}'");
        Assert.That(existing.Items.Select(item => new ProductReference(item.ProductType, item.ReferenceID)),
            Is.EquivalentTo(componentReferences),
            "Expected both typed component references to be persisted");
        BundleWritePortMock.Verify(port => port.UpdateBundle(existing), Times.Once);
        SellableItemPortMock.Verify(port => port.GetSellableItemsByProductReferencesAsync(
            It.Is<IReadOnlyCollection<ProductReference>>(references =>
                references.Count == 2 && references.All(componentReferences.Contains)),
            CancellationToken.None), Times.Once);
        CatalogProductSyncServiceMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.Bundle, bundleId) &&
                request.CurrentProduct.Name == "Old bundle" &&
                request.CurrentProduct.Description == "Previous description" &&
                request.UpdatedProduct.Name == "New bundle" &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object)),
            CancellationToken.None), Times.Once);
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        BundleRegistryPortMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        BundleWritePortMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
        CatalogProductSyncServiceMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject a bundle component without an active typed sellable item")]
    public async Task ShouldRejectComponentWithoutActiveTypedSellableItem()
    {
        // Given: only the Event sellable exists, but the request also contains a Recording with the same ID.
        string bundleId = Guid.NewGuid().ToString();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new BundleEntity { BundleID = bundleId, Name = "Existing bundle" }));
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByProductReferencesAsync(
                It.IsAny<IReadOnlyCollection<ProductReference>>(), CancellationToken.None))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new() { ProductType = ProductType.Event, ReferenceID = "shared-id", IsActive = true }
            ]));

        // When: an invalid Recording component is included.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "Updated bundle",
                [
                    new CreateBundleComponentCommand("shared-id", ProductType.DigitalRecording, 1),
                    new CreateBundleComponentCommand("shared-id", ProductType.Event, 1)
                ]),
            CancellationToken.None);

        // Then: the handler rejects the missing type-specific sellable before product coordination.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        BundleRegistryPortMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        SellableItemPortMock.Verify(port => port.GetSellableItemsByProductReferencesAsync(
            It.Is<IReadOnlyCollection<ProductReference>>(references =>
                references.Count == 2 &&
                references.Contains(new ProductReference(ProductType.DigitalRecording, "shared-id")) &&
                references.Contains(new ProductReference(ProductType.Event, "shared-id"))),
            CancellationToken.None), Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        BundleWritePortMock.VerifyNoOtherCalls();
        SellableItemPortMock.VerifyNoOtherCalls();
        CatalogProductSyncServiceMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
