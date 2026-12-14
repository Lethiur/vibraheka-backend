using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using MediatR;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Infrastructure;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.Repository;
namespace Infrastructure.Persistence.Catalog.Repositories;

public class SellableItemRepository(
    IAmazonDynamoDB client,
    IDynamoDBContext context,
    SellableItemEntityMapper mapper,
    ILogger<SellableItemRepository> logger)
    : GenericDynamoRepository<SellableItemDBModel>(context, client, logger), ISellableItemRepository
{
    private const int MaxConcurrentIndexQueries = 10;

    public async Task<Result<SellableItemEntity>> GetByReferenceIdAsync(string referenceId, CancellationToken ct)
    {
        return (await FindOneByIndex("ReferenceID-Index", referenceId, ct))
            .TapError(error =>
            {
                if (error == GenericPersistenceErrors.NoRecordsFound)
                {
                    logger.LogWarning(
                        "SellableItem not found in ReferenceID-Index for ReferenceId {ReferenceId}",
                        referenceId);
                }
            })
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemNotFound
                : CatalogErrors.FailedToQuerySellableItem)
            .Map(mapper.ToDomain);
    }

    /// <summary>
    /// Retrieves sellables for multiple references using bounded parallel queries against ReferenceID-Index.
    /// </summary>
    public async Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByReferenceIdsAsync(
        IReadOnlyCollection<string> referenceIds, CancellationToken ct)
    {
        string[] distinctReferenceIds = referenceIds
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (distinctReferenceIds.Length == 0)
        {
            return Result.Success<IReadOnlyCollection<SellableItemEntity>>([]);
        }

        List<SellableItemDBModel> models = [];
        foreach (string[] referenceBatch in distinctReferenceIds.Chunk(MaxConcurrentIndexQueries))
        {
            Result<List<SellableItemDBModel>>[] batchResults = await Task.WhenAll(
                referenceBatch.Select(referenceId => FindAllByIndexAsync("ReferenceID-Index", referenceId, ct)));

            for (int i = 0; i < referenceBatch.Length; i++)
            {
                Result<List<SellableItemDBModel>> queryResult = batchResults[i];
                if (queryResult.IsFailure)
                {
                    if (queryResult.Error == GenericPersistenceErrors.NoRecordsFound)
                    {
                        logger.LogWarning(
                            "SellableItem not found in ReferenceID-Index for ReferenceId {ReferenceId}",
                            referenceBatch[i]);
                        continue;
                    }

                    return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                        CatalogErrors.FailedToQuerySellableItem);
                }

                models.AddRange(queryResult.Value);
            }
        }

        return Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            models.ConvertAll(mapper.ToDomain));
    }

    public Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByProductReferencesAsync(
        IReadOnlyCollection<ProductReference> productReferences, CancellationToken ct)
    {
        if (productReferences.Count == 0)
        {
            return Task.FromResult(Result.Success<IReadOnlyCollection<SellableItemEntity>>([]));
        }

        HashSet<ProductReference> requestedReferences = productReferences.ToHashSet();
        return GetByReferenceIdsAsync(
                productReferences.Select(reference => reference.ReferenceId).Distinct(StringComparer.Ordinal).ToArray(),
                ct)
            .Map(candidates =>
            {
                List<SellableItemEntity> matched = [];
                foreach (SellableItemEntity item in candidates)
                {
                    if (item.ProductType.HasValue &&
                        requestedReferences.Contains(new ProductReference(item.ProductType.Value, item.ReferenceID)))
                    {
                        matched.Add(item);
                    }
                    else
                    {
                        logger.LogWarning(
                            "SellableItem {SellableItemId} for ReferenceId {ReferenceId} did not match requested ProductType (ActualProductType={ActualProductType}, SellableItemType={SellableItemType}, IsActive={IsActive})",
                            item.SellableItemID,
                            item.ReferenceID,
                            item.ProductType?.ToString() ?? "null",
                            item.Type,
                            item.IsActive);
                    }
                }

                return (IReadOnlyCollection<SellableItemEntity>)matched.ToArray();
            });
    }

    public Task<Result<SellableItemEntity>> FindByIDAsync(string sellableItemId,
        CancellationToken cancellationToken)
    {
        return FindByID(sellableItemId, cancellationToken)
            .TapError(error =>
            {
                if (error == GenericPersistenceErrors.NoRecordsFound)
                {
                    logger.LogWarning(
                        "SellableItem not found for SellableItemId {SellableItemId}",
                        sellableItemId);
                }
            })
            .Map(mapper.ToDomain)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemNotFound
                : CatalogErrors.FailedToQuerySellableItem);
    }

    public Task<Result<Unit>> UpdateNameAsync(string sellableItemId, string name, string modifiedBy,
        CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(SellableItemDBModel.SellableItemID), new AttributeValue { S = sellableItemId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #name = :name, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            AttributeNames =
            {
                ["#name"] = nameof(SellableItemDBModel.Name),
                ["#lastModified"] = nameof(SellableItemDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(SellableItemDBModel.LastModifiedBy)
            },
            AttributeValues =
            {
                { ":name", new AttributeValue { S = name } },
                { ":lastModified", new AttributeValue { S = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) } },
                { ":lastModifiedBy", new AttributeValue { S = modifiedBy } }
            }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(SellableItemDBModel.SellableItemID) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemNotFound
                : CatalogErrors.FailedToUpdateProduct);
    }
}
