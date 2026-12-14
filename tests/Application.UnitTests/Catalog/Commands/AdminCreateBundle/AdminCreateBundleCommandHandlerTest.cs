using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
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
        BundleComponentValidationServiceMock.Verify(
            service => service.ValidateActiveComponentsAsync(
                command.Components,
                CancellationToken.None),
            Times.Once);
        BundleWritePortMock.Verify(
            port => port.CreateBundle(
                It.Is<BundleEntity>(bundle =>
                    bundle.BundleID == result.Value &&
                    bundle.Name == command.Name &&
                    bundle.Description == command.Description &&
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
                    req.GatewayProduct.Description == command.Description &&
                    req.ProductType == ProductType.Bundle &&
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
    [DisplayName("Should trim bundle name and description when creating and registering the bundle")]
    public async Task ShouldTrimNameAndDescriptionWhenCreatingBundle()
    {
        ConfigureSuccessfulPersistence();
        AdminCreateBundleCommand command = new(
            "  Trimmed bundle  ",
            "  Trimmed bundle description  ",
            19.99m,
            CurrencyIsoCode.EUR,
            [
                new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1),
                new BundleComponentInput("event-001", ProductType.Event, 1)
            ]);

        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True,
            $"Expected bundle creation to succeed but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        BundleWritePortMock.Verify(
            port => port.CreateBundle(
                It.Is<BundleEntity>(bundle =>
                    bundle.Name == "Trimmed bundle" &&
                    bundle.Description == "Trimmed bundle description")),
            Times.Once);
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(req =>
                    req.Name == "Trimmed bundle" &&
                    req.GatewayProduct.Name == "Trimmed bundle" &&
                    req.GatewayProduct.Description == "Trimmed bundle description"),
                CancellationToken.None),
            Times.Once);
    }

    [Test]
    [DisplayName("Should preserve components that share a reference ID but have different product types")]
    public async Task ShouldCreateBundleWithReferenceIdCollisionAcrossProductTypes()
    {
        ConfigureSuccessfulPersistence();
        AdminCreateBundleCommand command = new(
            "Typed bundle",
            "Typed bundle description",
            12m,
            CurrencyIsoCode.EUR,
            [
                new BundleComponentInput("shared-reference", ProductType.DigitalRecording, 1),
                new BundleComponentInput("shared-reference", ProductType.Event, 2)
            ]);
        BundleEntity? capturedBundle = null;
        BundleWritePortMock
            .Setup(port => port.CreateBundle(It.IsAny<BundleEntity>()))
            .Callback<BundleEntity>(bundle => capturedBundle = bundle)
            .Returns(BundleWriteOperationMock.Object);

        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True,
            $"Expected typed references to resolve but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        BundleComponentValidationServiceMock.Verify(
            service => service.ValidateActiveComponentsAsync(command.Components, CancellationToken.None),
            Times.Once);
        Assert.That(capturedBundle, Is.Not.Null);
        Assert.That(capturedBundle!.Items, Has.Count.EqualTo(2));
        Assert.That(capturedBundle.Items.Select(item => (item.ProductType, item.ReferenceID)),
            Is.EqualTo(new[]
            {
                (ProductType.DigitalRecording, "shared-reference"),
                (ProductType.Event, "shared-reference")
            }));
    }

    [Test]
    [DisplayName("Should stop before Stripe or persistence when component validation fails")]
    public async Task ShouldStopWhenComponentValidationFails()
    {
        // Given: the component validation service rejects the bundle components.
        BundleComponentValidationServiceMock
            .Setup(service => service.ValidateActiveComponentsAsync(
                It.IsAny<IReadOnlyCollection<BundleComponentInput>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SellableItemNotFound));
        AdminCreateBundleCommand command = BuildValidCommand();

        // When: the bundle creation handler is executed.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the error is returned and no gateway/write calls occur.
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SellableItemNotFound));
        BundleComponentValidationServiceMock.Verify(
            service => service.ValidateActiveComponentsAsync(command.Components, CancellationToken.None),
            Times.Once);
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
