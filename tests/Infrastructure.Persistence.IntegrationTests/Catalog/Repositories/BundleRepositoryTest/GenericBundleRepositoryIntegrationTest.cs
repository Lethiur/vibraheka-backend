using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using Infrastructure.Persistence.Catalog.Repositories;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.BundleRepositoryTest;

public abstract class GenericBundleRepositoryIntegrationTest : TestBase
{
    protected BundleRepository BundleRepository = default!;
    protected IDynamoDBContext DynamoContext = default!;
    protected ILogger<BundleRepository> Logger = default!;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        base.OneTimeSetUp();
        Logger = CreateTestLogger<BundleRepository>();
        DynamoContext = CreateDynamoDBContext();
        BundleRepository = new BundleRepository(
            DynamoContext, _client, new BundleEntityMapper(), Logger);
    }

    [OneTimeTearDown]
    public void OneTimeTearDownContext()
    {
        DynamoContext.Dispose();
    }

    protected async Task CleanupBundle(string bundleId)
    {
        await DynamoContext.DeleteAsync<BundleDBModel>(bundleId);
    }
}
