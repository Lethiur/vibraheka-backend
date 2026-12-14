using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.UseCases;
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
    private Mock<IBundleComponentValidationService> BundleComponentValidationServiceMock = default!;
    private Mock<ISyncCatalogProductUpdateUseCase> SyncCatalogProductUpdateUseCaseMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateBundleCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        BundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        BundleWritePortMock = new Mock<IBundleWritePort>();
        BundleComponentValidationServiceMock = new Mock<IBundleComponentValidationService>();
        SyncCatalogProductUpdateUseCaseMock = new Mock<ISyncCatalogProductUpdateUseCase>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-001");

        Handler = new AdminUpdateBundleCommandHandler(
            BundleRegistryPortMock.Object,
            BundleWritePortMock.Object,
            BundleComponentValidationServiceMock.Object,
            SyncCatalogProductUpdateUseCaseMock.Object,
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
        BundleComponentInput[] componentInputs =
        [
            new("shared-id", ProductType.DigitalRecording, 2),
            new("shared-id", ProductType.Event, 1)
        ];
        BundleEntity? updatedBundle = null;
        Mock<ITransactionalWriteOperation> writeOperationMock = new();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        BundleComponentValidationServiceMock
            .Setup(service => service.ValidateActiveComponentsAsync(componentInputs, CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));
        BundleWritePortMock
            .Setup(port => port.UpdateBundle(It.IsAny<BundleEntity>()))
            .Callback<BundleEntity>(bundle => updatedBundle = bundle)
            .Returns(writeOperationMock.Object);
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: both products use the same reference ID but different product types.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "  New bundle  ",
                "  Updated bundle description  ",
                componentInputs),
            CancellationToken.None);

        // Then: validation and the coordinated update preserve each product type independently.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(updatedBundle, Is.Not.Null);
        Assert.That(updatedBundle!.BundleID, Is.EqualTo(bundleId));
        Assert.That(updatedBundle.Name, Is.EqualTo("New bundle"),
            $"Expected trimmed name but got '{updatedBundle.Name}'");
        Assert.That(updatedBundle.Description, Is.EqualTo("Updated bundle description"),
            $"Expected trimmed bundle description but got '{updatedBundle.Description}'");
        Assert.That(updatedBundle.Items.Select(item => new ProductReference(item.ProductType, item.ReferenceID)),
            Is.EquivalentTo(componentReferences),
            "Expected both typed component references to be persisted");
        Assert.That(existing.Name, Is.EqualTo("Old bundle"));
        Assert.That(existing.Description, Is.EqualTo("Previous description"));
        BundleWritePortMock.Verify(port => port.UpdateBundle(updatedBundle), Times.Once);
        BundleComponentValidationServiceMock.Verify(
            service => service.ValidateActiveComponentsAsync(componentInputs, CancellationToken.None),
            Times.Once);
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.Bundle, bundleId) &&
                ReferenceEquals(request.CurrentProduct, existing) &&
                ReferenceEquals(request.UpdatedProduct, updatedBundle) &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object)),
            CancellationToken.None), Times.Once);
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        BundleRegistryPortMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        BundleWritePortMock.VerifyNoOtherCalls();
        BundleComponentValidationServiceMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should forward previous and updated description to sync service when only description changes")]
    public async Task ShouldForwardDescriptionChangesWhenNameIsUnchanged()
    {
        string bundleId = Guid.NewGuid().ToString();
        BundleEntity existing = new()
        {
            BundleID = bundleId,
            Name = "Stable bundle",
            Description = "Original description"
        };
        BundleEntity? updatedBundle = null;
        Mock<ITransactionalWriteOperation> writeOperationMock = new();
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        BundleComponentValidationServiceMock
            .Setup(service => service.ValidateActiveComponentsAsync(
                It.IsAny<IReadOnlyCollection<BundleComponentInput>>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));
        BundleWritePortMock
            .Setup(port => port.UpdateBundle(It.IsAny<BundleEntity>()))
            .Callback<BundleEntity>(bundle => updatedBundle = bundle)
            .Returns(writeOperationMock.Object);
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "Stable bundle",
                "  New description  ",
                [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(updatedBundle, Is.Not.Null);
        Assert.That(updatedBundle!.Description, Is.EqualTo("New description"));
        Assert.That(existing.Description, Is.EqualTo("Original description"));
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                ReferenceEquals(request.CurrentProduct, existing) &&
                ReferenceEquals(request.UpdatedProduct, updatedBundle) &&
                request.CurrentProduct.Name == "Stable bundle" &&
                request.CurrentProduct.Description == "Original description" &&
                request.UpdatedProduct.Name == "Stable bundle" &&
                request.UpdatedProduct.Description == "New description"),
            CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should reject a bundle update when component validation fails")]
    public async Task ShouldRejectWhenComponentValidationFails()
    {
        // Given: the bundle exists, but component validation fails.
        string bundleId = Guid.NewGuid().ToString();
        BundleComponentInput[] componentInputs =
        [
            new("shared-id", ProductType.DigitalRecording, 1),
            new("shared-id", ProductType.Event, 1)
        ];
        BundleRegistryPortMock
            .Setup(port => port.GetByIdAsync(bundleId, CancellationToken.None))
            .ReturnsAsync(Result.Success(new BundleEntity { BundleID = bundleId, Name = "Existing bundle" }));
        BundleComponentValidationServiceMock
            .Setup(service => service.ValidateActiveComponentsAsync(componentInputs, CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SellableItemNotFound));

        // When: the update command is handled.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateBundleCommand(
                bundleId,
                "Updated bundle",
                "Updated bundle description",
                componentInputs),
            CancellationToken.None);

        // Then: the handler aborts before persistence or gateway sync.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound),
            $"Expected '{CatalogErrors.SellableItemNotFound}' but got '{result.Error}'");
        BundleRegistryPortMock.Verify(port => port.GetByIdAsync(bundleId, CancellationToken.None), Times.Once);
        BundleComponentValidationServiceMock.Verify(
            service => service.ValidateActiveComponentsAsync(componentInputs, CancellationToken.None),
            Times.Once);
        BundleRegistryPortMock.VerifyNoOtherCalls();
        BundleWritePortMock.VerifyNoOtherCalls();
        BundleComponentValidationServiceMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
