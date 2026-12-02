using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.SubscriptionPlanRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class SubscriptionPlanRepositoryIntegrationTest : GenericSubscriptionPlanRepositoryIntegrationTest
{
    private string? _lastCreatedPlanId;

    [TearDown]
    public async Task TearDown()
    {
        if (_lastCreatedPlanId is not null)
        {
            await CleanupSubscriptionPlanAsync(_lastCreatedPlanId);
            _lastCreatedPlanId = null;
        }
    }

    [Test]
    [Description("Should persist and retrieve a subscription plan via SaveSubscriptionPlanAsync and GetAllAsync")]
    public async Task ShouldSaveAndRetrieveSubscriptionPlan()
    {
        string planId = Guid.NewGuid().ToString();
        _lastCreatedPlanId = planId;

        SubscriptionPlanEntity entity = new()
        {
            SubscriptionPlanID = planId,
            Name = "Plan Integracion",
            Description = "Plan creado en test de integracion",
            IsActive = true,
            IncludesFullCatalog = true,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = "integration-test",
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "integration-test"
        };

        Result<SubscriptionPlanEntity> saveResult =
            await SubscriptionPlanRepository.SaveSubscriptionPlanAsync(entity, CancellationToken.None);

        Assert.That(saveResult.IsSuccess, Is.True,
            $"Expected save success but got: '{(saveResult.IsSuccess ? "N/A" : saveResult.Error)}'");

        Result<IEnumerable<SubscriptionPlanEntity>> getAllResult =
            await SubscriptionPlanRepository.GetAllAsync(CancellationToken.None);

        Assert.That(getAllResult.IsSuccess, Is.True);
        SubscriptionPlanEntity? found = getAllResult.Value.FirstOrDefault(p => p.SubscriptionPlanID == planId);
        Assert.That(found, Is.Not.Null);
        Assert.That(found!.Name, Is.EqualTo(entity.Name));
        Assert.That(found.IncludesFullCatalog, Is.True);
        Assert.That(found.IsActive, Is.True);
    }

    [Test]
    [Description("Should deactivate and re-activate an existing subscription plan in DynamoDB")]
    public async Task ShouldDeactivateAndActivateExistingSubscriptionPlan()
    {
        _lastCreatedPlanId = await SeedSubscriptionPlanAsync(isActive: true);

        Result<Unit> deactivateResult =
            await SubscriptionPlanRepository.DeActivateSubscriptionPlanAsync(_lastCreatedPlanId, CancellationToken.None);
        Assert.That(deactivateResult.IsSuccess, Is.True);

        Result<Unit> activateResult =
            await SubscriptionPlanRepository.ActivateSubscriptionPlanAsync(_lastCreatedPlanId, CancellationToken.None);
        Assert.That(activateResult.IsSuccess, Is.True);
    }

    [Test]
    [Description("Should return CAT-007 when deactivating a non-existent subscription plan")]
    public async Task ShouldReturnNotFoundWhenDeactivatingNonExistentPlan()
    {
        string nonExistentId = Guid.NewGuid().ToString();

        Result<Unit> result =
            await SubscriptionPlanRepository.DeActivateSubscriptionPlanAsync(nonExistentId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }

    [Test]
    [Description("Should return CAT-007 when activating a non-existent subscription plan")]
    public async Task ShouldReturnNotFoundWhenActivatingNonExistentPlan()
    {
        string nonExistentId = Guid.NewGuid().ToString();

        Result<Unit> result =
            await SubscriptionPlanRepository.ActivateSubscriptionPlanAsync(nonExistentId, CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.SubscriptionPlanNotFound));
    }
}
