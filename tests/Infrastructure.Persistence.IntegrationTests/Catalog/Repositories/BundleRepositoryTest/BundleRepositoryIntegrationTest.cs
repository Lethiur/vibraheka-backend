using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.BundleRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class BundleRepositoryIntegrationTest : GenericBundleRepositoryIntegrationTest
{
    private readonly List<string> CreatedBundleIds = [];

    [TearDown]
    public async Task TearDown()
    {
        foreach (string bundleId in CreatedBundleIds)
        {
            await CleanupBundle(bundleId);
        }

        CreatedBundleIds.Clear();
    }

    [Test]
    [DisplayName("Should save and retrieve a bundle with its components")]
    public async Task ShouldSaveAndRetrieveBundleWithComponents()
    {
        // Given: a valid bundle aggregate with a heterogeneous component.
        BundleEntity bundle = new()
        {
            BundleID = $"bundle-integration-{Guid.NewGuid()}",
            Name = "Integration bundle",
            IsActive = true,
            Created = DateTimeOffset.UtcNow,
            LastModified = DateTimeOffset.UtcNow,
            CreatedBy = "integration-test",
            LastModifiedBy = "integration-test",
            Items =
            [
                new BundleItemEntity
                {
                    BundleItemID = Guid.NewGuid().ToString(),
                    BundleID = string.Empty,
                    ReferenceID = "event-integration-001",
                    ProductType = ProductType.Event,
                    Quantity = 2
                }
            ]
        };
        bundle.Items[0].BundleID = bundle.BundleID;

        // When: the aggregate is saved and loaded back.
        Result<BundleEntity> saveResult = await BundleRepository.SaveAsync(bundle, CancellationToken.None);
        Assert.That(saveResult.IsSuccess, Is.True,
            $"Expected save success but got '{(saveResult.IsSuccess ? "N/A" : saveResult.Error)}'");
        CreatedBundleIds.Add(bundle.BundleID);
        Result<BundleEntity> loadResult = await BundleRepository.GetByIdAsync(
            bundle.BundleID, CancellationToken.None);

        // Then: both operations succeed and nested data is preserved.
        Assert.That(loadResult.IsSuccess, Is.True,
            $"Expected load success but got '{(loadResult.IsSuccess ? "N/A" : loadResult.Error)}'");
        Assert.That(loadResult.Value.Items.Single().ReferenceID, Is.EqualTo("event-integration-001"),
            "Expected component reference to round-trip");
        Assert.That(loadResult.Value.Items.Single().Quantity, Is.EqualTo(2),
            "Expected component quantity to round-trip");

        // The same aggregate is also covered through collection and deletion operations,
        // which protects the repository contract used by the public catalog query.
        Result<IEnumerable<BundleEntity>> allResult =
            await BundleRepository.GetAllAsync(CancellationToken.None);
        Result<Unit> deleteResult =
            await BundleRepository.DeleteAsync(bundle.BundleID, CancellationToken.None);
        Result<BundleEntity> missingResult =
            await BundleRepository.GetByIdAsync(bundle.BundleID, CancellationToken.None);

        Assert.That(allResult.IsSuccess, Is.True,
            $"Expected GetAllAsync success but got '{(allResult.IsSuccess ? "N/A" : allResult.Error)}'");
        Assert.That(allResult.Value.Any(item => item.BundleID == bundle.BundleID),
            Is.True, "Expected saved bundle in GetAllAsync results");
        Assert.That(deleteResult.IsSuccess, Is.True,
            $"Expected DeleteAsync success but got '{(deleteResult.IsSuccess ? "N/A" : deleteResult.Error)}'");
        if (deleteResult.IsSuccess)
        {
            CreatedBundleIds.Remove(bundle.BundleID);
        }
        Assert.That(missingResult.IsFailure, Is.True, "Expected deleted bundle to be absent");
    }
}
