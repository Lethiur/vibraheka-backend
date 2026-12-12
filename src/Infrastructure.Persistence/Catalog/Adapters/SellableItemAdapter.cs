using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Repositories;
using MediatR;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace Infrastructure.Persistence.Catalog.Adapters;

public class SellableItemAdapter(ISellableItemRepository repository, ISellableItemPriceRepository sellableItemPriceRepository) : ISellableItemPort
{
    public Task<Result<SellableItemEntity>> GetSellableItemByIdAsync(string sellableItemId, CancellationToken cancellationToken)
    {
        return repository.FindByIDAsync(sellableItemId, cancellationToken);
    }

    public async Task<Result<SellableItemEntity>> GetSellableItemByProductReferenceAsync(
        ProductReference productReference, CancellationToken cancellationToken)
    {
        Result<IReadOnlyCollection<SellableItemEntity>> result =
            await GetSellableItemsByProductReferencesAsync([productReference], cancellationToken);
        return result.Bind(items => items.Count == 1
            ? Result.Success(items.Single())
            : Result.Failure<SellableItemEntity>(CatalogErrors.SellableItemNotFound));
    }

    public async Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetSellableItemsByProductReferencesAsync(
        IReadOnlyCollection<ProductReference> productReferences, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ProductReference[] distinctReferences = productReferences.Distinct().ToArray();
        if (distinctReferences.Length == 0)
        {
            return Result.Success<IReadOnlyCollection<SellableItemEntity>>([]);
        }

        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await repository.GetByProductReferencesAsync(distinctReferences, cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return sellablesResult;
        }

        HashSet<ProductReference> requestedReferences = distinctReferences.ToHashSet();
        SellableItemEntity[] matchedSellables = sellablesResult.Value
            .Where(sellable => sellable.ProductType is ProductType productType &&
                requestedReferences.Contains(new ProductReference(productType, sellable.ReferenceID)))
            .ToArray();
        HashSet<ProductReference> foundReferences = matchedSellables
            .Select(sellable => sellable.ProductType is ProductType productType
                ? new ProductReference(productType, sellable.ReferenceID)
                : null)
            .OfType<ProductReference>()
            .ToHashSet();
        if (matchedSellables.Length != distinctReferences.Length ||
            foundReferences.Count != distinctReferences.Length)
        {
            return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(CatalogErrors.SellableItemNotFound);
        }

        Result<IReadOnlyCollection<SellableItemPriceEntity>> pricesResult =
            await sellableItemPriceRepository.GetBySellableItemIdsAsync(
                matchedSellables.Select(sellable => sellable.SellableItemID).ToArray(),
                cancellationToken);
        if (pricesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(pricesResult.Error);
        }

        Dictionary<string, List<SellableItemPriceEntity>> pricesBySellableItem =
            pricesResult.Value
                .GroupBy(price => price.SellableItemID)
                .ToDictionary(group => group.Key, group => group.ToList());
        foreach (SellableItemEntity sellable in matchedSellables)
        {
            sellable.Prices = pricesBySellableItem.TryGetValue(
                sellable.SellableItemID, out List<SellableItemPriceEntity>? prices) ? prices : [];
        }

        return Result.Success<IReadOnlyCollection<SellableItemEntity>>(matchedSellables);
    }

    /// <summary>
    /// Composes the bulk sellable and price reads while retaining an explicit failure
    /// when any requested reference has no sellable.
    /// </summary>
    public async Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetSellableItemsByReferencesAsync(
        IReadOnlyCollection<string> referenceIDs, CancellationToken cancellationToken)
    {
        // An empty request has no items to enrich and must not trigger repository reads.
        cancellationToken.ThrowIfCancellationRequested();
        if (referenceIDs.Count == 0)
        {
            return Result.Success<IReadOnlyCollection<SellableItemEntity>>([]);
        }

        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await repository.GetByReferenceIdsAsync(referenceIDs, cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return sellablesResult;
        }

        HashSet<string> foundReferences = sellablesResult.Value
            .Select(sellable => sellable.ReferenceID)
            .ToHashSet();
        if (referenceIDs.Any(referenceID => !foundReferences.Contains(referenceID)))
        {
            return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                CatalogErrors.SellableItemNotFound);
        }

        Result<IReadOnlyCollection<SellableItemPriceEntity>> pricesResult =
            await sellableItemPriceRepository.GetBySellableItemIdsAsync(
                sellablesResult.Value.Select(sellable => sellable.SellableItemID).ToArray(),
                cancellationToken);
        if (pricesResult.IsFailure)
        {
            return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(pricesResult.Error);
        }

        Dictionary<string, List<SellableItemPriceEntity>> pricesBySellableItem =
            pricesResult.Value
                .GroupBy(price => price.SellableItemID)
                .ToDictionary(group => group.Key, group => group.ToList());
        foreach (SellableItemEntity sellable in sellablesResult.Value)
        {
            sellable.Prices = pricesBySellableItem.TryGetValue(sellable.SellableItemID, out List<SellableItemPriceEntity>? prices)
                ? prices
                : [];
        }

        return sellablesResult;
    }

    public Task<Result<SellableItemEntity>> GetSellableItemByReferenceAsync(
        string referenceID, CancellationToken cancellationToken)
    {
        return repository.GetByReferenceIdAsync(referenceID, cancellationToken).BindTry(
            async sellableItem =>
            {
                var pricesResult = await sellableItemPriceRepository.GetBySellableItemIdAsync(sellableItem.SellableItemID, cancellationToken);
                return pricesResult.Map(prices =>
                {
                    sellableItem.Prices = prices;
                    return sellableItem;
                });
            });
    }

    public Task<Result<Unit>> DeactivateSellableItemAsync(string referenceID, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    public Task<Result<Unit>> ActivateSellableItemAsync(string referenceID, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    public Task<Result<Unit>> DeleteSellableItemAsync(string referenceID, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    public Task<Result<Unit>> UpdateNameAsync(string sellableItemId, string name, string modifiedBy,
        CancellationToken cancellationToken)
    {
        return repository.UpdateNameAsync(sellableItemId, name, modifiedBy, cancellationToken);
    }
}
