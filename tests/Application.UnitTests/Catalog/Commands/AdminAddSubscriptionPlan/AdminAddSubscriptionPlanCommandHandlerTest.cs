using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddSubscriptionPlan;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminAddSubscriptionPlanCommandHandlerTest : GenericAdminAddSubscriptionPlanTest
{
    [Test]
    [DisplayName("Should return success with SubscriptionPlanID when sellable item registration and persistence succeed")]
    public async Task ShouldReturnSuccessWithSubscriptionPlanIdWhenBothPortsSucceed()
    {
        // Given
        AdminAddSubscriptionPlanCommand command = BuildValidCommand();
        SubscriptionPlanEntity? capturedRegisteredEntity = null;
        SubscriptionPlanEntity? capturedSavedEntity = null;

        RegisterSellableItemPortMock
            .Setup(x => x.RegisterSellableItemAsync(
                It.IsAny<ProductEntity>(),
                It.IsAny<Money>(),
                It.IsAny<PriceKind>(),
                It.IsAny<BillingInterval?>(),
                It.IsAny<CancellationToken>()))
            .Callback<ProductEntity, Money, PriceKind, BillingInterval?, CancellationToken>((e, _, _, _, _) =>
                capturedRegisteredEntity = e as SubscriptionPlanEntity)
            .ReturnsAsync(Result.Success(Unit.Value));

        SubscriptionPlanPortMock
            .Setup(x => x.SaveSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), It.IsAny<CancellationToken>()))
            .Callback<SubscriptionPlanEntity, CancellationToken>((e, _) => capturedSavedEntity = e)
            .ReturnsAsync((SubscriptionPlanEntity e, CancellationToken _) => Result.Success(e));

        // When
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error: '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(Guid.TryParse(result.Value, out _), Is.True,
            $"Expected a valid GUID SubscriptionPlanID but got '{result.Value}'");
        Assert.That(capturedRegisteredEntity, Is.Not.Null);
        Assert.That(capturedSavedEntity, Is.Not.Null);
        Assert.That(capturedSavedEntity!.SubscriptionPlanID, Is.EqualTo(result.Value));
        Assert.That(capturedRegisteredEntity!.SubscriptionPlanID, Is.EqualTo(capturedSavedEntity.SubscriptionPlanID));
        Assert.That(capturedSavedEntity.IsActive, Is.True);
        Assert.That(capturedSavedEntity.IncludesFullCatalog, Is.EqualTo(command.IncludesFullCatalog));
        Assert.That(capturedSavedEntity.CreatedBy, Is.EqualTo("admin-user-id"));
        Assert.That(capturedSavedEntity.LastModifiedBy, Is.EqualTo("admin-user-id"));

        RegisterSellableItemPortMock.Verify(
            x => x.RegisterSellableItemAsync(
                It.Is<ProductEntity>(e =>
                    e.Name == command.Name &&
                    e.Description == command.Description &&
                    e.IsActive &&
                    e.ID == result.Value),
                It.Is<Money>(m => m.Amount == command.Price && m.CurrencyCode == command.CurrencyCode),
                It.Is<PriceKind>(k => k == PriceKind.Recurring),
                It.Is<BillingInterval?>(i => i == command.Interval),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);

        SubscriptionPlanPortMock.Verify(
            x => x.SaveSubscriptionPlanAsync(
                It.Is<SubscriptionPlanEntity>(e =>
                    e.SubscriptionPlanID == result.Value &&
                    e.Name == command.Name &&
                    e.Description == command.Description &&
                    e.IncludesFullCatalog == command.IncludesFullCatalog &&
                    e.IsActive &&
                    e.CreatedBy == "admin-user-id"),
                It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);

        RegisterSellableItemPortMock.VerifyNoOtherCalls();
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure and not persist subscription plan when SellableItemPort fails")]
    public async Task ShouldReturnFailureAndNotPersistWhenSellableItemRegistrationFails()
    {
        // Given
        AdminAddSubscriptionPlanCommand command = BuildValidCommand();
        string expectedError = CatalogErrors.FailedToCreateProduct;

        RegisterSellableItemPortMock
            .Setup(x => x.RegisterSellableItemAsync(
                It.IsAny<ProductEntity>(),
                It.IsAny<Money>(),
                It.IsAny<PriceKind>(),
                It.IsAny<BillingInterval?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(expectedError));

        // When
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(expectedError));

        RegisterSellableItemPortMock.Verify(
            x => x.RegisterSellableItemAsync(
                It.Is<ProductEntity>(e => e.Name == command.Name && e.Description == command.Description),
                It.Is<Money>(m => m.Amount == command.Price && m.CurrencyCode == command.CurrencyCode),
                PriceKind.Recurring,
                command.Interval,
                CancellationToken.None),
            Times.Once);

        SubscriptionPlanPortMock.Verify(
            x => x.SaveSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), It.IsAny<CancellationToken>()),
            Times.Never);

        RegisterSellableItemPortMock.VerifyNoOtherCalls();
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure when persistence fails after sellable item registration succeeds")]
    public async Task ShouldReturnFailureWhenSubscriptionPlanPersistenceFails()
    {
        // Given
        AdminAddSubscriptionPlanCommand command = BuildValidCommand();
        string expectedError = CatalogErrors.FailedToCreateProduct;

        RegisterSellableItemPortMock
            .Setup(x => x.RegisterSellableItemAsync(
                It.IsAny<ProductEntity>(),
                It.IsAny<Money>(),
                It.IsAny<PriceKind>(),
                It.IsAny<BillingInterval?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        SubscriptionPlanPortMock
            .Setup(x => x.SaveSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<SubscriptionPlanEntity>(expectedError));

        // When
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(expectedError));

        RegisterSellableItemPortMock.Verify(
            x => x.RegisterSellableItemAsync(
                It.Is<ProductEntity>(e => e.Name == command.Name),
                It.Is<Money>(m => m.Amount == command.Price && m.CurrencyCode == command.CurrencyCode),
                PriceKind.Recurring,
                command.Interval,
                CancellationToken.None),
            Times.Once);

        SubscriptionPlanPortMock.Verify(
            x => x.SaveSubscriptionPlanAsync(
                It.Is<SubscriptionPlanEntity>(e => e.Name == command.Name),
                CancellationToken.None),
            Times.Once);

        RegisterSellableItemPortMock.VerifyNoOtherCalls();
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
    }
}
