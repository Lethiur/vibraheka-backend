using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddSubscriptionPlan;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminAddSubscriptionPlanCommandHandlerTest : GenericAdminAddSubscriptionPlanTest
{
    [Test]
    [DisplayName("Should register subscription plan and recurring price in the common transaction")]
    public async Task ShouldRegisterSubscriptionPlanWithRecurringPriceAtomically()
    {
        // Given: the common registration service accepts the subscription plan and its price.
        AdminAddSubscriptionPlanCommand command = BuildValidCommand();
        SellableItemRegistrationRequest? capturedRequest = null;
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .Callback<SellableItemRegistrationRequest, CancellationToken>((request, _) => capturedRequest = request)
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the handler processes the command.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: one registration request carries the domain entity, typed sellable, recurring price and interval.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got failure with error '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(Guid.TryParse(result.Value, out _), Is.True,
            $"Expected a valid plan ID but got '{result.Value}'");
        Assert.That(capturedRequest, Is.Not.Null, "Expected the common registration request to be captured");
        Assert.That(capturedRequest!.GatewayProduct, Is.TypeOf<SubscriptionPlanEntity>());
        SubscriptionPlanEntity capturedPlan = (SubscriptionPlanEntity)capturedRequest.GatewayProduct;
        Assert.That(capturedPlan.SubscriptionPlanID, Is.EqualTo(result.Value));
        Assert.That(capturedPlan.IncludesFullCatalog, Is.EqualTo(command.IncludesFullCatalog));
        Assert.That(capturedPlan.CreatedBy, Is.EqualTo("admin-user-id"));
        Assert.That(capturedPlan.LastModifiedBy, Is.EqualTo("admin-user-id"));
        Assert.That(capturedRequest.ReferenceId, Is.EqualTo(result.Value));
        Assert.That(capturedRequest.ProductType, Is.EqualTo(ProductType.SubscriptionPlan));
        Assert.That(capturedRequest.Type, Is.EqualTo(SellableItemType.SubscriptionPlan));
        Assert.That(capturedRequest.Kind, Is.EqualTo(PriceKind.Recurring));
        Assert.That(capturedRequest.Price, Is.EqualTo(new Money(command.Price, command.CurrencyCode)));
        Assert.That(capturedRequest.Interval, Is.EqualTo(command.Interval));
        Assert.That(capturedRequest.AdditionalWriteOperations, Has.Count.EqualTo(1));
        Assert.That(capturedRequest.AdditionalWriteOperations,
            Contains.Item(SubscriptionPlanWriteOperationMock.Object));

        SubscriptionPlanWritePortMock.Verify(
            port => port.CreateSubscriptionPlan(
                It.Is<SubscriptionPlanEntity>(plan =>
                    plan.SubscriptionPlanID == result.Value &&
                    plan.Name == command.Name &&
                    plan.Description == command.Description &&
                    plan.IncludesFullCatalog == command.IncludesFullCatalog &&
                    plan.IsActive &&
                    plan.CreatedBy == "admin-user-id")),
            Times.Once);
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(request =>
                    request.GatewayProduct.ID == result.Value &&
                    request.ReferenceId == result.Value &&
                    request.ProductType == ProductType.SubscriptionPlan &&
                    request.Kind == PriceKind.Recurring &&
                    request.Interval == command.Interval &&
                    request.Price.Amount == command.Price &&
                    request.Price.CurrencyCode == command.CurrencyCode &&
                    request.AdditionalWriteOperations != null &&
                    request.AdditionalWriteOperations.Contains(SubscriptionPlanWriteOperationMock.Object)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);

        SubscriptionPlanWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
        SubscriptionPlanWriteOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return registration failure without persisting a separate subscription plan")]
    public async Task ShouldReturnFailureWhenAtomicRegistrationFails()
    {
        // Given: registration fails while persisting the gateway and local catalog writes.
        AdminAddSubscriptionPlanCommand command = BuildValidCommand();
        string expectedError = CatalogErrors.FailedToCreateProduct;
        RegistrationServiceMock
            .Setup(service => service.RegisterAsync(
                It.IsAny<SellableItemRegistrationRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(expectedError));

        // When: the handler processes the command.
        Result<string> result = await Handler.Handle(command, CancellationToken.None);

        // Then: the transaction failure is returned and no separate repository save is attempted.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with plan ID '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(expectedError),
            $"Expected error '{expectedError}' but got '{result.Error}'");
        SubscriptionPlanWritePortMock.Verify(
            port => port.CreateSubscriptionPlan(
                It.Is<SubscriptionPlanEntity>(plan => plan.Name == command.Name)),
            Times.Once);
        RegistrationServiceMock.Verify(
            service => service.RegisterAsync(
                It.Is<SellableItemRegistrationRequest>(request =>
                    request.ProductType == ProductType.SubscriptionPlan &&
                    request.Kind == PriceKind.Recurring &&
                    request.Interval == command.Interval &&
                    request.AdditionalWriteOperations != null &&
                    request.AdditionalWriteOperations.Contains(SubscriptionPlanWriteOperationMock.Object)),
                It.Is<CancellationToken>(token => token == CancellationToken.None)),
            Times.Once);

        SubscriptionPlanWritePortMock.VerifyNoOtherCalls();
        RegistrationServiceMock.VerifyNoOtherCalls();
        SubscriptionPlanWriteOperationMock.VerifyNoOtherCalls();
    }
}
