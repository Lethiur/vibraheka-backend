using CSharpFunctionalExtensions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.SellableItemRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class GetByProductReferencesAsyncIntegrationTest : GenericSellableItemRepositoryIntegrationTest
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
    [System.ComponentModel.DisplayName("Should distinguish matching reference IDs by product type")]
    public async Task ShouldReturnOnlyRequestedProductReferences()
    {
        // Given: two products use the same reference ID under distinct product types.
        string sharedReferenceId = Guid.NewGuid().ToString();
        string recordingSellableId =
            await SeedSellableItemAsync(sharedReferenceId, ProductType.DigitalRecording);
        string eventSellableId =
            await SeedSellableItemAsync(sharedReferenceId, ProductType.Event);
        CreatedSellableItemIds.Add(recordingSellableId);
        CreatedSellableItemIds.Add(eventSellableId);

        // When: the repository resolves both typed references in one operation.
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await SellableItemRepository.GetByProductReferencesAsync(
            [
                new ProductReference(ProductType.DigitalRecording, sharedReferenceId),
                new ProductReference(ProductType.Event, sharedReferenceId)
            ],
            CancellationToken.None);

        // Then: both stored sellables retain the correct type and distinct persistence ID.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value, Has.Count.EqualTo(2));
        Assert.That(result.Value.Select(item => (item.ProductType, item.SellableItemID)),
            Is.EquivalentTo(new[]
            {
                ((ProductType?)ProductType.DigitalRecording, recordingSellableId),
                ((ProductType?)ProductType.Event, eventSellableId)
            }));
    }
}
