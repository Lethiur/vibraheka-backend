using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateSubscriptionPlan;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateSubscriptionPlanCommandHandlerTest
{
    private Mock<ISubscriptionPlanPort> _planPortMock = default!;
    private Mock<ISellableItemPort> _sellableItemPortMock = default!;
    private Mock<IProductUpdateWritePort> _productUpdatePortMock = default!;
    private Mock<ICurrentUserService> _currentUserMock = default!;
    private AdminUpdateSubscriptionPlanCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _planPortMock = new Mock<ISubscriptionPlanPort>();
        _sellableItemPortMock = new Mock<ISellableItemPort>();
        _productUpdatePortMock = new Mock<IProductUpdateWritePort>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(x => x.UserId).Returns("admin-user-1");

        _handler = new AdminUpdateSubscriptionPlanCommandHandler(
            _planPortMock.Object,
            _sellableItemPortMock.Object,
            _productUpdatePortMock.Object,
            _currentUserMock.Object,
            Mock.Of<ILogger<AdminUpdateSubscriptionPlanCommandHandler>>());
    }

    [Test]
    [DisplayName("Should return CAT-007 when subscription plan does not exist")]
    public async Task ShouldReturnNotFoundWhenPlanDoesNotExist()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Failure<SubscriptionPlanEntity>(CatalogErrors.SubscriptionPlanNotFound));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "Plan Pro", "Updated plan description", true),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }

    [Test]
    [DisplayName("Should sync Stripe, update plan, and update SellableItem name when Name changed")]
    public async Task ShouldUpdateStripePlanAndSellableItemName()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SubscriptionPlanEntity { SubscriptionPlanID = id, Name = "Plan Basic", IncludesFullCatalog = false }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-plan-1",
                ReferenceID = id,
                ExternalProductID = "prod_plan_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_plan_123", "Plan Pro", "Updated plan description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _planPortMock
            .Setup(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _sellableItemPortMock
            .Setup(x => x.UpdateNameAsync("si-plan-1", "Plan Pro", "admin-user-1", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "Plan Pro", "Updated plan description", true),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _planPortMock.Verify(x => x.UpdateSubscriptionPlanAsync(
            It.Is<SubscriptionPlanEntity>(p =>
                p.SubscriptionPlanID == id &&
                p.Name == "Plan Pro" &&
                p.Description == "Updated plan description" &&
                p.IncludesFullCatalog &&
                p.LastModifiedBy == "admin-user-1"),
            CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync("si-plan-1", "Plan Pro", "admin-user-1", CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should not update SellableItem name when Name has not changed")]
    public async Task ShouldSkipSellableItemNameUpdateWhenNameUnchanged()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SubscriptionPlanEntity { SubscriptionPlanID = id, Name = "Plan Same", IncludesFullCatalog = false }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-plan-1",
                ReferenceID = id,
                ExternalProductID = "prod_plan_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_plan_123", "Plan Same", "Updated plan description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _planPortMock
            .Setup(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "Plan Same", "Updated plan description", true),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.VerifyAll();
        _planPortMock.Verify(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should abort without updating DynamoDB when Stripe product update fails")]
    public async Task ShouldAbortWithoutUpdatingDynamoDbWhenStripeFails()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SubscriptionPlanEntity { SubscriptionPlanID = id, Name = "Plan Basic" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-plan-1",
                ReferenceID = id,
                ExternalProductID = "prod_plan_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_plan_123", "Plan Pro", "Updated plan description", CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("S-004"));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "Plan Pro", "Updated plan description", true),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct));
        _planPortMock.Verify(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should not update SellableItem name when DynamoDB plan update fails")]
    public async Task ShouldNotUpdateSellableItemNameWhenPlanUpdateFails()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SubscriptionPlanEntity { SubscriptionPlanID = id, Name = "Plan Basic" }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-plan-1",
                ReferenceID = id,
                ExternalProductID = "prod_plan_123"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_plan_123", "Plan Pro", "Updated plan description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _planPortMock
            .Setup(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SubscriptionPlanNotFound));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "Plan Pro", "Updated plan description", true),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should skip Stripe and SellableItemPort while updating plan when only IncludesFullCatalog changed")]
    public async Task ShouldSkipStripeAndSellableItemWhenOnlyIncludesFullCatalogChanged()
    {
        string id = Guid.NewGuid().ToString();
        _planPortMock
            .Setup(x => x.GetByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SubscriptionPlanEntity
            {
                SubscriptionPlanID = id,
                Name = "Plan Same",
                Description = "Same Description",
                IncludesFullCatalog = false
            }));

        _planPortMock
            .Setup(x => x.UpdateSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateSubscriptionPlanCommand(id, "  Plan Same  ", "  Same Description  ", true),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.VerifyNoOtherCalls();
        _sellableItemPortMock.VerifyNoOtherCalls();
        _planPortMock.Verify(x => x.UpdateSubscriptionPlanAsync(
            It.Is<SubscriptionPlanEntity>(p =>
                p.SubscriptionPlanID == id &&
                p.Name == "Plan Same" &&
                p.Description == "Same Description" &&
                p.IncludesFullCatalog &&
                p.LastModifiedBy == "admin-user-1"),
            CancellationToken.None), Times.Once);
    }
}
