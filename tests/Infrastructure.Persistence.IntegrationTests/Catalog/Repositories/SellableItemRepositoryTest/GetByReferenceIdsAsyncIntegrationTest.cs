using System.ComponentModel;
using CSharpFunctionalExtensions;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.SellableItemRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class GetByReferenceIdsAsyncIntegrationTest : GenericSellableItemRepositoryIntegrationTest
{
    private readonly List<string> CreatedSellableItemIds = [];

    [TearDown]
    public async Task TearDown()
    {
        foreach (string sellableItemId in CreatedSellableItemIds)
        {
            await CleanupSellableItem(sellableItemId);
        }

        CreatedSellableItemIds.Clear();
    }

    [Test]
    [DisplayName("Should return mapped sellables for multiple references")]
    public async Task ShouldReturnMappedSellablesForMultipleReferences()
    {
        // Given: two sellables are persisted with distinct references.
        string firstReference = Guid.NewGuid().ToString();
        string secondReference = Guid.NewGuid().ToString();
        CreatedSellableItemIds.Add(await SeedSellableItemAsync(firstReference));
        CreatedSellableItemIds.Add(await SeedSellableItemAsync(secondReference));

        // When: both references are loaded in one bulk operation.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await SellableItemRepository.GetByReferenceIdsAsync(
                [firstReference, secondReference],
                CancellationToken.None);

        // Then: both persisted entities are mapped and returned.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Select(item => item.ReferenceID),
            Is.EquivalentTo([firstReference, secondReference]),
            "Expected both requested references to be returned");
    }
}
