using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminActivateProduct;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminActivateProduct;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminActivateProductCommandHandlerTest
{
    private Mock<IRecordingRegistryPort> _registryPortMock = default!;
    private Mock<IEventRepositoryPort> _eventRepositoryMock = default!;
    private Mock<ISubscriptionPlanPort> _subscriptionPlanPortMock = default!;
    private Mock<IBundleRegistryPort> _bundleRegistryPortMock = default!;
    private Mock<ILogger<AdminActivateProductCommandHandler>> _loggerMock = default!;
    private AdminActivateProductCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _registryPortMock = new Mock<IRecordingRegistryPort>();
        _eventRepositoryMock = new Mock<IEventRepositoryPort>();
        _subscriptionPlanPortMock = new Mock<ISubscriptionPlanPort>();
        _bundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        _loggerMock = new Mock<ILogger<AdminActivateProductCommandHandler>>();

        _handler = new AdminActivateProductCommandHandler(
            _registryPortMock.Object,
            _eventRepositoryMock.Object,
            _subscriptionPlanPortMock.Object,
            _bundleRegistryPortMock.Object,
            _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should activate subscription plan when ProductType is SubscriptionPlan")]
    public async Task ShouldActivateSubscriptionPlanWhenTypeIsSubscriptionPlan()
    {
        string planId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.SubscriptionPlan, planId);

        _subscriptionPlanPortMock
            .Setup(x => x.ActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);

        _subscriptionPlanPortMock.Verify(
            x => x.ActivateSubscriptionPlanAsync(
                It.Is<string>(id => id == planId),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);

        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-007 when subscription plan does not exist")]
    public async Task ShouldReturnNotFoundWhenSubscriptionPlanDoesNotExist()
    {
        string planId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.SubscriptionPlan, planId);

        _subscriptionPlanPortMock
            .Setup(x => x.ActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SubscriptionPlanNotFound));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));

        _subscriptionPlanPortMock.Verify(
            x => x.ActivateSubscriptionPlanAsync(planId, CancellationToken.None),
            Times.Once);
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should activate recording when ProductType is DigitalRecording")]
    public async Task ShouldActivateRecordingWhenTypeIsDigitalRecording()
    {
        string recordingId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.DigitalRecording, recordingId);

        _registryPortMock
            .Setup(x => x.ActivateRecordingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _registryPortMock.Verify(x => x.ActivateRecordingAsync(recordingId, CancellationToken.None), Times.Once);
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should activate event when ProductType is Event")]
    public async Task ShouldActivateEventWhenTypeIsEvent()
    {
        string eventId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.Event, eventId);

        _eventRepositoryMock
            .Setup(x => x.ActivateEventAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _eventRepositoryMock.Verify(x => x.ActivateEventAsync(eventId, CancellationToken.None), Times.Once);
        _eventRepositoryMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should activate bundle when ProductType is Bundle")]
    public async Task ShouldActivateBundleWhenTypeIsBundle()
    {
        string bundleId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.Bundle, bundleId);

        _bundleRegistryPortMock
            .Setup(x => x.ActivateBundleAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _bundleRegistryPortMock.Verify(x => x.ActivateBundleAsync(bundleId, CancellationToken.None), Times.Once);
        _bundleRegistryPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-018 when bundle to activate does not exist")]
    public async Task ShouldReturnNotFoundWhenBundleDoesNotExist()
    {
        string bundleId = Guid.NewGuid().ToString();
        AdminActivateProductCommand command = new(ProductType.Bundle, bundleId);

        _bundleRegistryPortMock
            .Setup(x => x.ActivateBundleAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.BundleNotFound));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound));
        _bundleRegistryPortMock.Verify(x => x.ActivateBundleAsync(bundleId, CancellationToken.None), Times.Once);
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-006 when ProductType is unsupported")]
    public async Task ShouldReturnInvalidProductTypeWhenTypeIsUnsupported()
    {
        AdminActivateProductCommand command = new(ProductType.Therapy, Guid.NewGuid().ToString());

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.InvalidProductType));

        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
    }
}
