using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using Infrastructure.Persistence.Catalog.Repositories;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.SubscriptionPlanRepositoryTest;

public abstract class GenericSubscriptionPlanRepositoryIntegrationTest : TestBase
{
    protected SubscriptionPlanRepository SubscriptionPlanRepository = default!;
    protected IDynamoDBContext DynamoContext = default!;
    protected ILogger<SubscriptionPlanRepository> Logger = default!;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        base.OneTimeSetUp();
        Logger = CreateTestLogger<SubscriptionPlanRepository>();
        DynamoContext = CreateDynamoDBContext();
        SubscriptionPlanRepository = new SubscriptionPlanRepository(
            _client,
            DynamoContext,
            new SubscriptionPlanEntityMapper(),
            Logger);
    }

    [OneTimeTearDown]
    public void OneTimeTearDownContext()
    {
        DynamoContext.Dispose();
    }

    protected async Task CleanupSubscriptionPlanAsync(string subscriptionPlanId)
    {
        try
        {
            await DynamoContext.DeleteAsync<SubscriptionPlanDBModel>(subscriptionPlanId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Could not cleanup SubscriptionPlan {subscriptionPlanId}: {ex.Message}");
        }
    }

    protected async Task<string> SeedSubscriptionPlanAsync(bool isActive = true)
    {
        SubscriptionPlanDBModel model = new()
        {
            SubscriptionPlanID = Guid.NewGuid().ToString(),
            Name = _faker.Commerce.ProductName(),
            Description = _faker.Lorem.Sentence(),
            IsActive = isActive,
            IncludesFullCatalog = true,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = "integration-test",
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "integration-test",
        };
        await DynamoContext.SaveAsync(model);
        return model.SubscriptionPlanID;
    }
}
