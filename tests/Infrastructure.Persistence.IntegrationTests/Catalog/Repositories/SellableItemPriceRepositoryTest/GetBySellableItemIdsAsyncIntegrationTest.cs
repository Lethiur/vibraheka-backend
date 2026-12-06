using System.ComponentModel;
using CSharpFunctionalExtensions;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;

namespace Infrastructure.Persistence.IntegrationTests.Catalog.Repositories.SellableItemPriceRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class GetBySellableItemIdsAsyncIntegrationTest
    : GenericSellableItemPriceRepositoryIntegrationTest
{
    private readonly List<string> CreatedPriceIds = [];

    [TearDown]
    public async Task TearDown()
    {
        foreach (string priceId in CreatedPriceIds)
        {
            await CleanupSellableItemPrice(priceId);
        }

        CreatedPriceIds.Clear();
    }

    [Test]
    [DisplayName("Should return mapped prices for multiple sellable IDs")]
    public async Task ShouldReturnMappedPricesForMultipleSellableIds()
    {
        // Given: each sellable has a persisted price.
        string firstSellableId = Guid.NewGuid().ToString();
        string secondSellableId = Guid.NewGuid().ToString();
        CreatedPriceIds.Add(await SeedSellableItemPriceAsync(firstSellableId, PriceKind.OneTime));
        CreatedPriceIds.Add(await SeedSellableItemPriceAsync(secondSellableId, PriceKind.OneTime));

        // When: prices are loaded in bulk.
        Result<IReadOnlyCollection<SellableItemPriceEntity>> result =
            await SellableItemPriceRepository.GetBySellableItemIdsAsync(
                [firstSellableId, secondSellableId],
                CancellationToken.None);

        // Then: each persisted price is mapped and associated with its owner.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(result.Value.Select(price => price.SellableItemID),
            Is.EquivalentTo([firstSellableId, secondSellableId]),
            "Expected one price for each requested sellable");
    }
}
