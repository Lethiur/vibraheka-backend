using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminDeactivateProduct;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminDeactivateProduct;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminDeactivateProductCommandHandlerTest
{
    private Mock<IRecordingRegistryPort> _registryPortMock = default!;
    private Mock<IEventRepositoryPort> _eventRepositoryMock = default!;
    private Mock<ISubscriptionPlanPort> _subscriptionPlanPortMock = default!;
    private Mock<IBundleRegistryPort> _bundleRegistryPortMock = default!;
    private Mock<ILogger<AdminDeactivateProductCommandHandler>> _loggerMock = default!;
    private AdminDeactivateProductCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _registryPortMock = new Mock<IRecordingRegistryPort>();
        _eventRepositoryMock = new Mock<IEventRepositoryPort>();
        _subscriptionPlanPortMock = new Mock<ISubscriptionPlanPort>();
        _bundleRegistryPortMock = new Mock<IBundleRegistryPort>();
        _loggerMock = new Mock<ILogger<AdminDeactivateProductCommandHandler>>();

        _handler = new AdminDeactivateProductCommandHandler(
            _registryPortMock.Object,
            _eventRepositoryMock.Object,
            _subscriptionPlanPortMock.Object,
            _bundleRegistryPortMock.Object,
            _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should deactivate subscription plan when ProductType is SubscriptionPlan")]
    public async Task ShouldDeactivateSubscriptionPlanWhenTypeIsSubscriptionPlan()
    {
        string planId = Guid.NewGuid().ToString();
        AdminDeActivateProductCommand command = new(ProductType.SubscriptionPlan, planId);

        _subscriptionPlanPortMock
            .Setup(x => x.DeActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);

        _subscriptionPlanPortMock.Verify(
            x => x.DeActivateSubscriptionPlanAsync(
                It.Is<string>(id => id == planId),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);

        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-007 when subscription plan to deactivate does not exist")]
    public async Task ShouldReturnNotFoundWhenSubscriptionPlanDoesNotExist()
    {
        string planId = Guid.NewGuid().ToString();
        AdminDeActivateProductCommand command = new(ProductType.SubscriptionPlan, planId);

        _subscriptionPlanPortMock
            .Setup(x => x.DeActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SubscriptionPlanNotFound));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));

        _subscriptionPlanPortMock.Verify(
            x => x.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None),
            Times.Once);
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-006 when ProductType is unsupported")]
    public async Task ShouldReturnInvalidProductTypeWhenTypeIsUnsupported()
    {
        AdminDeActivateProductCommand command = new(ProductType.Therapy, Guid.NewGuid().ToString());

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.InvalidProductType));

        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should deactivate bundle when ProductType is Bundle")]
    public async Task ShouldDeactivateBundleWhenTypeIsBundle()
    {
        string bundleId = Guid.NewGuid().ToString();
        AdminDeActivateProductCommand command = new(ProductType.Bundle, bundleId);

        _bundleRegistryPortMock
            .Setup(x => x.DeactivateBundleAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _bundleRegistryPortMock.Verify(x => x.DeactivateBundleAsync(bundleId, CancellationToken.None), Times.Once);
        _bundleRegistryPortMock.VerifyNoOtherCalls();
        _registryPortMock.VerifyNoOtherCalls();
        _eventRepositoryMock.VerifyNoOtherCalls();
        _subscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return CAT-018 when bundle to deactivate does not exist")]
    public async Task ShouldReturnNotFoundWhenBundleDoesNotExist()
    {
        string bundleId = Guid.NewGuid().ToString();
        AdminDeActivateProductCommand command = new(ProductType.Bundle, bundleId);

        _bundleRegistryPortMock
            .Setup(x => x.DeactivateBundleAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.BundleNotFound));

        Result<Unit> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.BundleNotFound));
        _bundleRegistryPortMock.Verify(x => x.DeactivateBundleAsync(bundleId, CancellationToken.None), Times.Once);
        _bundleRegistryPortMock.VerifyNoOtherCalls();
    }
}
