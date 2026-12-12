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
    // Keep filter expressions below DynamoDB's expression-size limit while still
    // reducing the operation to one scan per reference chunk.
    private const int MaxFilterValues = 50;

    public async Task<Result<SellableItemEntity>> GetByReferenceIdAsync(string referenceId, CancellationToken ct)
    {
        return (await FindOneByIndex("ReferenceID-Index", referenceId, ct))
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SellableItemNotFound
                : CatalogErrors.FailedToQuerySellableItem)
            .Map(mapper.ToDomain);
    }

    /// <summary>
    /// Retrieves sellables for multiple references with chunked table scans, avoiding
    /// one repository call per bundle.
    /// </summary>
    public async Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByReferenceIdsAsync(
        IReadOnlyCollection<string> referenceIds, CancellationToken ct)
    {
        List<SellableItemDBModel> models = [];
        foreach (string[] referenceChunk in referenceIds.Distinct().Chunk(MaxFilterValues))
        {
            DynamoExpression filter = new()
            {
                Expression = $"ReferenceID IN ({string.Join(", ", referenceChunk.Select((_, index) => $":reference{index}"))})",
                AttributeValues = referenceChunk
                    .Select((referenceId, index) => new
                    {
                        Key = $":reference{index}",
                        Value = new AttributeValue { S = referenceId }
                    })
                    .ToDictionary(item => item.Key, item => item.Value)
            };

            Result<List<SellableItemDBModel>> batchResult = await ScanWithFilterAsync(filter, ct);
            if (batchResult.IsFailure)
            {
                return Result.Failure<IReadOnlyCollection<SellableItemEntity>>(
                    CatalogErrors.FailedToQuerySellableItem);
            }

            models.AddRange(batchResult.Value);
        }

        return Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            models.ConvertAll(mapper.ToDomain));
    }

    public async Task<Result<IReadOnlyCollection<SellableItemEntity>>> GetByProductReferencesAsync(
        IReadOnlyCollection<ProductReference> productReferences, CancellationToken ct)
    {
        if (productReferences.Count == 0)
        {
            return Result.Success<IReadOnlyCollection<SellableItemEntity>>([]);
        }

        Result<IReadOnlyCollection<SellableItemEntity>> candidatesResult =
            await GetByReferenceIdsAsync(
                productReferences.Select(reference => reference.ReferenceId).Distinct(StringComparer.Ordinal).ToArray(),
                ct);
        if (candidatesResult.IsFailure)
        {
            return candidatesResult;
        }

        HashSet<ProductReference> requestedReferences = productReferences.ToHashSet();
        return Result.Success<IReadOnlyCollection<SellableItemEntity>>(
            candidatesResult.Value
                .Where(item => item.ProductType.HasValue &&
                    requestedReferences.Contains(new ProductReference(item.ProductType.Value, item.ReferenceID)))
                .ToArray());
    }

    public Task<Result<SellableItemEntity>> FindByIDAsync(string sellableItemId,
        CancellationToken cancellationToken)
    {
        return FindByID(sellableItemId, cancellationToken)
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
