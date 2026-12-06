using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminCreateBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminCreateBundleCommandHandlerTest : GenericAdminCreateBundleTest
{
    [Test]
    [DisplayName("Should validate active components and register bundle atomically with its one-time price")]
    public async Task ShouldSaveComponentsAndRegisterOneTimePrice()
    {
        // Given: active component sellables and shared sellable registration succeed.
        ConfigureSuccessfulPersistence();
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: the bundle creation handler is executed.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: component sellables are verified and the bundle write operation is passed into atomic registration.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected bundle creation to succeed but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        SellableItemPortMock.Verify(
            port => port.GetSellableItemsByReferencesAsync(
                It.Is<IReadOnlyCollection<string>>(refs =>
                    refs.SequenceEqual(new[] { "recording-001", "event-001" })),
                CancellationToken.None),
            Times.Once);
        BundleWritePortMock.Verify(
            port => port.CreateBundle(
                It.Is<BundleEntity>(bundle =>
                    bundle.BundleID == result.Value &&
                    bundle.Name == command.Name &&
                    bundle.IsActive &&
                    bundle.Items.Count == 2 &&
                    bundle.Items.Any(item =>
                        item.ReferenceID == "recording-001" &&
                        item.ProductType == ProductType.DigitalRecording &&
                        item.Quantity == 2) &&
                    bundle.Items.Any(item =>
                        item.ReferenceID == "event-001" &&
                        item.ProductType == ProductType.Event &&
                        item.Quantity == 1))),
            Times.Once);
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(req =>
                    req.GatewayProduct.ID == result.Value &&
                    req.ReferenceId == result.Value &&
                    req.Name == command.Name &&
                    req.Type == SellableItemType.Bundle &&
                    req.Price.Amount == command.Price &&
                    req.Price.CurrencyCode == command.Currency &&
                    req.Kind == PriceKind.OneTime &&
                    req.Interval == null &&
                    req.AdditionalWriteOperations != null &&
                    req.AdditionalWriteOperations.Count == 1 &&
                    req.AdditionalWriteOperations.Contains(BundleWriteOperationMock.Object)),
                CancellationToken.None),
            Times.Once,
            "Expected the shared registration service to receive the bundle price and bundle write operation");
    }

    [Test]
    [DisplayName("Should stop before Stripe or persistence when component sellable lookup fails")]
    public async Task ShouldStopWhenComponentLookupFails()
    {
        // Given: the component lookup returns a catalog error.
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IReadOnlyCollection<SellableItemEntity>>(CatalogErrors.SellableItemNotFound));
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: the bundle creation handler is executed.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the error is returned and no gateway/write calls occur.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        BundleWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject bundle creation with CAT-001 when any component sellable is missing")]
    public async Task ShouldRejectWhenComponentSellableIsMissing()
    {
        // Given: only one of the two requested component sellables is returned.
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-recording-001",
                    ReferenceID = "recording-001",
                    Name = "Recording 001",
                    IsActive = true
                }
            ]));
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: the bundle creation handler is executed.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: CAT-001 is returned before Stripe or bundle persistence.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        BundleWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should reject bundle creation with CAT-001 when any component sellable is inactive")]
    public async Task ShouldRejectWhenComponentSellableIsInactive()
    {
        // Given: both sellables exist, but one is inactive.
        SellableItemPortMock
            .Setup(port => port.GetSellableItemsByReferencesAsync(
                It.IsAny<IReadOnlyCollection<string>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            [
                new SellableItemEntity
                {
                    SellableItemID = "sellable-recording-001",
                    ReferenceID = "recording-001",
                    Name = "Recording 001",
                    IsActive = true
                },
                new SellableItemEntity
                {
                    SellableItemID = "sellable-event-001",
                    ReferenceID = "event-001",
                    Name = "Event 001",
                    IsActive = false
                }
            ]));
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: the bundle creation handler is executed.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: CAT-001 is returned before Stripe or bundle persistence.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        BundleWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should propagate registration failure without separate bundle cleanup")]
    public async Task ShouldPropagateRegistrationFailure()
    {
        // Given: components are active, but shared registration fails.
        ConfigureSuccessfulPersistence();
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>("CAT-REGISTRATION"));
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: bundle creation is handled.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the registration error is propagated.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo("CAT-REGISTRATION"));
        BundleWritePortMock.Verify(port => port.CreateBundle(It.IsAny<BundleEntity>()), Times.Once);
        BundleWritePortMock.VerifyNoOtherCalls();
    }
}
