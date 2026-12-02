using System.ComponentModel;
using CSharpFunctionalExtensions;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Queries.AdminGetAllSubscriptionPlans;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Queries.AdminGetAllSubscriptionPlans;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class GetAllSubscriptionPlansQueryHandlerTest : GenericGetAllSubscriptionPlansTest
{
    [Test]
    [DisplayName("Should return success with subscription plans when port succeeds")]
    public async Task ShouldReturnSubscriptionPlansWhenPortSucceeds()
    {
        // Given
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<SubscriptionPlanEntity> expectedPlans =
        [
            new() { SubscriptionPlanID = "plan-1", Name = "Plan Basico", Description = "Desc 1", IsActive = true, IncludesFullCatalog = false, Created = now },
            new() { SubscriptionPlanID = "plan-2", Name = "Plan Total", Description = "Desc 2", IsActive = false, IncludesFullCatalog = true, Created = now }
        ];

        SubscriptionPlanPortMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<IEnumerable<SubscriptionPlanEntity>>(expectedPlans));

        // When
        Result<IEnumerable<SubscriptionPlanEntity>> result =
            await Handler.Handle(new GetAllSubscriptionPlansQuery(), CancellationToken.None);

        // Then
        Assert.That(result.IsSuccess, Is.True);
        List<SubscriptionPlanEntity> plans = result.Value.ToList();
        Assert.That(plans, Has.Count.EqualTo(2));
        Assert.That(plans.Select(p => p.SubscriptionPlanID), Is.EquivalentTo(new[] { "plan-1", "plan-2" }));

        SubscriptionPlanPortMock.Verify(
            x => x.GetAllAsync(It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure when SubscriptionPlanPort returns an error")]
    public async Task ShouldPropagateFailureWhenPortFails()
    {
        // Given
        SubscriptionPlanPortMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<IEnumerable<SubscriptionPlanEntity>>(CatalogErrors.FailedToQuerySubscriptionPlans));

        // When
        Result<IEnumerable<SubscriptionPlanEntity>> result =
            await Handler.Handle(new GetAllSubscriptionPlansQuery(), CancellationToken.None);

        // Then
        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToQuerySubscriptionPlans));

        SubscriptionPlanPortMock.Verify(
            x => x.GetAllAsync(It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
            Times.Once);
        SubscriptionPlanPortMock.VerifyNoOtherCalls();
    }
}
