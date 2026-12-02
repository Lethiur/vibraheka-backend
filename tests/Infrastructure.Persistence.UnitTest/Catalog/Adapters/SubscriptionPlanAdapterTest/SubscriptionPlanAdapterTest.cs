using System.ComponentModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Adapters;
using Infrastructure.Persistence.Catalog.Repositories;
using MediatR;
using Moq;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Catalog.Adapters.SubscriptionPlanAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class SubscriptionPlanAdapterTest
{
    private Mock<ISubscriptionPlanRepository> _repositoryMock = default!;
    private SubscriptionPlanAdapter _adapter = default!;

    [SetUp]
    public void SetUp()
    {
        _repositoryMock = new Mock<ISubscriptionPlanRepository>();
        _adapter = new SubscriptionPlanAdapter(_repositoryMock.Object);
    }

    [Test]
    [DisplayName("Should delegate ActivateSubscriptionPlanAsync with exact id and cancellationToken")]
    public async Task ShouldDelegateActivateSubscriptionPlanAsync()
    {
        string planId = Guid.NewGuid().ToString();
        _repositoryMock
            .Setup(x => x.ActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _adapter.ActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _repositoryMock.Verify(x => x.ActivateSubscriptionPlanAsync(planId, CancellationToken.None), Times.Once);
        _repositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should delegate DeActivateSubscriptionPlanAsync and propagate CAT-007 on failure")]
    public async Task ShouldDelegateDeActivateSubscriptionPlanAsync()
    {
        string planId = Guid.NewGuid().ToString();
        _repositoryMock
            .Setup(x => x.DeActivateSubscriptionPlanAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Unit>(CatalogErrors.SubscriptionPlanNotFound));

        Result<Unit> result = await _adapter.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
        _repositoryMock.Verify(x => x.DeActivateSubscriptionPlanAsync(planId, CancellationToken.None), Times.Once);
        _repositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should delegate SaveSubscriptionPlanAsync with exact entity and cancellationToken")]
    public async Task ShouldDelegateSaveSubscriptionPlanAsync()
    {
        SubscriptionPlanEntity entity = new() { SubscriptionPlanID = Guid.NewGuid().ToString(), Name = "Plan" };
        _repositoryMock
            .Setup(x => x.SaveSubscriptionPlanAsync(It.IsAny<SubscriptionPlanEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(entity));

        Result<SubscriptionPlanEntity> result =
            await _adapter.SaveSubscriptionPlanAsync(entity, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value, Is.SameAs(entity));
        _repositoryMock.Verify(x => x.SaveSubscriptionPlanAsync(entity, CancellationToken.None), Times.Once);
        _repositoryMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should delegate GetAllAsync with exact cancellationToken")]
    public async Task ShouldDelegateGetAllAsync()
    {
        IEnumerable<SubscriptionPlanEntity> plans = [new() { SubscriptionPlanID = "plan-1", Name = "Plan 1" }];
        _repositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(plans));

        Result<IEnumerable<SubscriptionPlanEntity>> result = await _adapter.GetAllAsync(CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Value.Count(), Is.EqualTo(1));
        _repositoryMock.Verify(x => x.GetAllAsync(CancellationToken.None), Times.Once);
        _repositoryMock.VerifyNoOtherCalls();
    }
}
