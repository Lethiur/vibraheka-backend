using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Common.Extensions.Results;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Infrastructure;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace Infrastructure.Persistence.Catalog.Repositories;

public class SellableItemPriceRepository(
    IAmazonDynamoDB client,
    IDynamoDBContext context,
    SellableItemPriceEntityMapper mapper,
    ILogger<SellableItemPriceRepository> logger)
    : GenericDynamoRepository<SellableItemPriceDBModel>(context, client, logger), ISellableItemPriceRepository
{
    // Keep filter expressions below DynamoDB's expression-size limit while still
    // reducing the operation to one scan per sellable chunk.
    private const int MaxFilterValues = 50;

    public async Task<Result<SellableItemPriceEntity>> GetBySellableItemIdAndKindAsync(
        string sellableItemId, PriceKind kind, CancellationToken ct)
    {
        DynamoExpression expression = new()
        {
            IndexName = "SellableItemID-Kind-Index",
            Expression = "#sid = :sid AND #kind = :kind",
            AttributeNames = new Dictionary<string, string> { ["#sid"] = "SellableItemID", ["#kind"] = "Kind", },
            AttributeValues = new Dictionary<string, AttributeValue>
            {
                [":sid"] = new AttributeValue { S = sellableItemId },
                [":kind"] = new AttributeValue { S = kind.ToString() },
            },
        };

        return await QueryIndexAsync(expression, ct)
            .Bind(items => items.Count > 0
                ? Result.Success(mapper.ToDomain(items[0]))
                : Result.Failure<SellableItemPriceEntity>(CatalogErrors.SellableItemPriceNotFound))
            .MapError(error => error == CatalogErrors.SellableItemPriceNotFound
                ? error
                : CatalogErrors.FailedToQuerySellableItemPrice);
    }

    /// <summary>
    /// Retrieves all prices for multiple sellables with chunked table scans.
    /// </summary>
    public async Task<Result<IReadOnlyCollection<SellableItemPriceEntity>>> GetBySellableItemIdsAsync(
        IReadOnlyCollection<string> sellableItemIds, CancellationToken ct)
    {
        List<SellableItemPriceDBModel> models = [];
        foreach (string[] sellableItemIdChunk in sellableItemIds.Distinct().Chunk(MaxFilterValues))
        {
            DynamoExpression filter = new()
            {
                Expression = $"SellableItemID IN ({string.Join(", ", sellableItemIdChunk.Select((_, index) => $":sellableItem{index}"))})",
                AttributeValues = sellableItemIdChunk
                    .Select((sellableItemId, index) => new
                    {
                        Key = $":sellableItem{index}",
                        Value = new AttributeValue { S = sellableItemId }
                    })
                    .ToDictionary(item => item.Key, item => item.Value)
            };

            Result<List<SellableItemPriceDBModel>> batchResult = await ScanWithFilterAsync(filter, ct);
            if (batchResult.IsFailure)
            {
                return Result.Failure<IReadOnlyCollection<SellableItemPriceEntity>>(
                    CatalogErrors.FailedToQuerySellableItemPrice);
            }

            models.AddRange(batchResult.Value);
        }

        return Result.Success<IReadOnlyCollection<SellableItemPriceEntity>>(
            models.ConvertAll(mapper.ToDomain));
    }

    public async Task<Result<List<SellableItemPriceEntity>>> GetBySellableItemIdAsync(string sellableItemId,
        CancellationToken ct)
    {
        return await FindAllByIndexAsync("SellableItemID-Index", sellableItemId, ct)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemPriceNotFound
                : CatalogErrors.FailedToQuerySellableItemPrice)
            .Map(models => models.ConvertAll(mapper.ToDomain))
            .OnFailureCompensateWhen(error => error == CatalogErrors.SellableItemPriceNotFound, _ => Task.FromResult(Result.Success<List<SellableItemPriceEntity>>([])));
    }

    public Task<Result<SellableItemPriceEntity>> GetBySellableItemPriceIdAsync(string sellableItemPriceId,
        CancellationToken cancellationToken)
    {
        return FindByID(sellableItemPriceId, cancellationToken)
            .Map(mapper.ToDomain)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemPriceNotFound
                : CatalogErrors.FailedToQuerySellableItemPrice);
    }

    public Task<Result<IEnumerable<SellableItemPriceEntity>>> GetAllActivePricesBySellableItemId(string sellableItemId,
        CancellationToken cancellationToken)
    {
        return GetBySellableItemIdAsync(sellableItemId, cancellationToken)
            .Map(prices => prices.Where(price => price.IsActive));
    }
}
