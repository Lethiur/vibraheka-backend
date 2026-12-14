using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateSubscriptionPlan;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateSubscriptionPlanCommandHandlerTest
{
    private Mock<ISubscriptionPlanPort> SubscriptionPlanPortMock = default!;
    private Mock<ISubscriptionPlanWritePort> SubscriptionPlanWritePortMock = default!;
    private Mock<ISyncCatalogProductUpdateUseCase> SyncCatalogProductUpdateUseCaseMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateSubscriptionPlanCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        SubscriptionPlanPortMock = new Mock<ISubscriptionPlanPort>();
        SubscriptionPlanWritePortMock = new Mock<ISubscriptionPlanWritePort>();
        SyncCatalogProductUpdateUseCaseMock = new Mock<ISyncCatalogProductUpdateUseCase>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-1");

        Handler = new AdminUpdateSubscriptionPlanCommandHandler(
            SubscriptionPlanPortMock.Object,
            SubscriptionPlanWritePortMock.Object,
            SyncCatalogProductUpdateUseCaseMock.Object,
            CurrentUserServiceMock.Object,
            Mock.Of<ILogger<AdminUpdateSubscriptionPlanCommandHandler>>());
    }

    [Test]
    [DisplayName("Should coordinate the updated subscription plan and catalog product")]
    public async Task ShouldCoordinateUpdatedSubscriptionPlanAndCatalogProduct()
    {
        // Given: an existing plan and a transactional write operation.
        string planId = Guid.NewGuid().ToString();
        SubscriptionPlanEntity existing = new()
        {
            SubscriptionPlanID = planId,
            Name = "Basic",
            Description = "Old description"
        };
        Mock<VibraHeka.Application.Abstractions.Transactions.ITransactionalWriteOperation> writeOperationMock = new();
        SubscriptionPlanPortMock
            .Setup(port => port.GetByIdAsync(planId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        SubscriptionPlanWritePortMock
            .Setup(port => port.UpdateSubscriptionPlan(existing))
            .Returns(writeOperationMock.Object);
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the plan is updated.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(planId, "  Pro  ", "  Pro description  ", true),
            CancellationToken.None);

        // Then: the plan-specific changes and catalog identity reach the coordinator.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        SubscriptionPlanWritePortMock.Verify(port => port.UpdateSubscriptionPlan(
            It.Is<SubscriptionPlanEntity>(plan =>
                plan.SubscriptionPlanID == planId &&
                plan.Name == "Pro" &&
                plan.Description == "Pro description" &&
                plan.IncludesFullCatalog &&
                plan.LastModifiedBy == "admin-user-1")),
            Times.Once);
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.SubscriptionPlan, planId) &&
                request.CurrentProduct.Name == "Basic" &&
                request.UpdatedProduct.Name == "Pro" &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object) &&
                request.PersistenceFailureError == CatalogErrors.FailedToUpdateProduct),
            CancellationToken.None),
            Times.Once);
        SubscriptionPlanPortMock.Verify(port => port.GetByIdAsync(planId, CancellationToken.None), Times.Once);
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
        SubscriptionPlanWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return not found without coordinating a missing subscription plan")]
    public async Task ShouldReturnNotFoundWithoutCoordinatingMissingPlan()
    {
        // Given: the plan registry cannot find the requested plan.
        string planId = Guid.NewGuid().ToString();
        SubscriptionPlanPortMock
            .Setup(port => port.GetByIdAsync(planId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SubscriptionPlanEntity>(CatalogErrors.SubscriptionPlanNotFound));

        // When: the update is handled.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(planId, "Pro", "Pro description", true),
            CancellationToken.None);

        // Then: the not-found error is returned and no write is coordinated.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound),
            $"Expected '{CatalogErrors.SubscriptionPlanNotFound}' but got '{result.Error}'");
        SubscriptionPlanPortMock.Verify(port => port.GetByIdAsync(planId, CancellationToken.None), Times.Once);
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
        SubscriptionPlanWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyNoOtherCalls();
    }
}
