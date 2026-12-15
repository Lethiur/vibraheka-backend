using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.Repository;

public abstract class GenericDynamoRepository<T>(
    IDynamoDBContext context,
    IAmazonDynamoDB client,
    ILogger<GenericDynamoRepository<T>> logger)
{
    /// <summary>
    /// Retrieves an entity of type T from the DynamoDB table by its unique ID.
    /// </summary>
    /// <param name="ID">The unique identifier of the entity to be retrieved.</param>
    /// <returns>
    /// A <see cref="Maybe{T}"/> containing the entity if found, or <see cref="Maybe{T}.None"/> if the entity is not found or an error occurs.
    /// </returns>
    protected async Task<Result<T>> FindByID(string ID, CancellationToken token)
    {
        logger.LogInformation("Retrieving entity of type {EntityType} by ID  {ID}", typeof(T).Name, ID);
        try
        {
            T model = await context.LoadAsync<T>(ID, token);
            return Maybe.From(model).ToResult(GenericPersistenceErrors.NoRecordsFound).Tap(_ =>
            {
                logger.LogInformation("Successfully retrieved of type {EntityType} entity with ID: {EntityID}",
                    typeof(T).Name, ID);
            });
        }
        catch (Exception e)
        {
            return Result.Failure<T>(HandleError(e));
        }
    }

    /// <summary>
    /// Retrieves an entity of type T from the DynamoDB table by its unique ID and range key.
    /// </summary>
    /// <param name="idValue">The unique identifier of the entity.</param>
    /// <param name="rangeKeyValue">The range key associated with the entity.</param>
    /// <param name="cancellationToken">The token used to halt the operation</param>
    /// <returns>
    /// A <see cref="Result{T}"/> containing the entity if found, or a failure result with an error message if the entity is not found or an error occurs.
    /// </returns>
    protected async Task<Result<T>> FindByIdAndRangeKey(string idValue, object rangeKeyValue,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Retrieving entity of type {EntityType} by ID  {ID} and range key {RangeKey}",
            typeof(T).Name, idValue, rangeKeyValue);

        try
        {
            T? model = await context.LoadAsync<T>(idValue, rangeKeyValue, cancellationToken);
            return Maybe.From(model)
                .ToResult(GenericPersistenceErrors.NoRecordsFound);
        }
        catch (Exception e)
        {
            return Result.Failure<T>(HandleError(e));
        }
    }

    /// <summary>
    /// Retrieves a list of entities of type T from the DynamoDB table based on the specified index name and index value.
    /// </summary>
    /// <param name="indexName">The name of the index to query against.</param>
    /// <param name="indexValue">The value of the index to match in the query.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>
    /// A <see cref="Result{List{T}}"/> containing a list of entities if found, or a failure result if no records are found or an error occurs.
    /// </returns>
    protected async Task<Result<List<T>>> FindAllByIndexAsync(string indexName, string indexValue,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Retrieving entity of type {EntityType} using index {IndexName} with value {IndexValue}", typeof(T).Name,
            indexName, indexValue);
        QueryConfig queryConfig = new() { IndexName = indexName };
        try
        {
            IAsyncSearch<T>? search = context.QueryAsync<T>(indexValue, queryConfig);
            List<T>? models = await search.GetRemainingAsync(cancellationToken);

            return Maybe.From(models)
                .ToResult(GenericPersistenceErrors.NoRecordsFound)
                .Ensure(modelsResult => modelsResult.Count > 0, GenericPersistenceErrors.NoRecordsFound);
        }
        catch (Exception e)
        {
            return Result.Failure<List<T>>(HandleError(e));
        }
    }

    /// <summary>
    /// Retrieves a single entity of type T from the DynamoDB table using a specified index name and index value.
    /// </summary>
    /// <param name="indexName">The name of the index used to query the table.</param>
    /// <param name="indexValue">The value of the index key to be used for the query.</param>
    /// <param name="cancellationToken">A token to observe while waiting for the task to complete.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> containing the first entity that matches the specified index value,
    /// or an error result if no records are found or an error occurs during the operation.
    /// </returns>
    protected Task<Result<T>> FindOneByIndex(string indexName, string indexValue,
        CancellationToken cancellationToken)
    {
        return FindAllByIndexAsync(indexName, indexValue, cancellationToken).Map(models => models.First());
    }

    /// <summary>
    /// Saves an entity of type T to the DynamoDB table.
    /// </summary>
    /// <param name="entity">The entity of type T to be saved to the table.</param>
    /// <param name="token">The cancellation token to preemptively cancel the operation if needed.</param>
    /// <returns>
    /// A <see cref="Result{Unit}"/> representing the success or failure of the save operation.
    /// In case of failure, it contains an error message.
    /// </returns>
    protected async Task<Result<Unit>> Save(T entity, CancellationToken token = default)
    {
        try
        {
            await context.SaveAsync(entity, token);
            logger.LogInformation("Successfully saved entity of type {EntityType}", typeof(T).Name);
            return Unit.Value;
        }
        catch (Exception e)
        {
            return Result.Failure<Unit>(HandleError(e));
        }
    }

    /// <summary>
    /// Saves a collection of entities of type T to the DynamoDB table.
    /// </summary>
    /// <param name="entities">The collection of entities to be saved.</param>
    /// <param name="token">The cancellation token to observe while waiting for the operation to complete.</param>
    /// <returns>
    /// A <see cref="Result{Unit}"/> indicating success if all entities are saved successfully,
    /// or a failure result with an appropriate error message if an error occurs during the operation.
    /// </returns>
    protected async Task<Result<Unit>> SaveManyAsync(IReadOnlyCollection<T> entities, CancellationToken token = default)
    {
        try
        {
            IBatchWrite<T> batchWrite = context.CreateBatchWrite<T>();
            batchWrite.AddPutItems(entities);
            await batchWrite.ExecuteAsync(token);
            return Unit.Value;
        }
        catch (Exception e)
        {
            return Result.Failure<Unit>(HandleError(e));
        }
    }

    /// <summary>
    /// Deletes an entity of type T from the associated DynamoDB table.
    /// </summary>
    /// <param name="entity">The entity to be deleted from the DynamoDB table.</param>
    /// <param name="token">A cancellation token that can be used to cancel the delete operation.</param>
    /// <returns>
    /// A <see cref="Result{Unit}"/> indicating the success or failure of the operation.
    /// </returns>
    protected async Task<Result<Unit>> Delete(T entity, CancellationToken token)
    {
        try
        {
            logger.LogInformation("Deleting entity of type {EntityType}", typeof(T).Name);
            await context.DeleteAsync(entity, token);
            return Unit.Value;
        }
        catch (Exception e)
        {
            return Result.Failure<Unit>(HandleError(e));
        }
    }

    /// <summary>
    /// Updates an existing item in the DynamoDB table using the specified key, update expression, and optional condition expression.
    /// </summary>
    /// <param name="key">A dictionary representing the primary key of the item to update.</param>
    /// <param name="update">A <see cref="DynamoExpression"/> representing the update expression and its associated attributes.</param>
    /// <param name="condition">An optional <see cref="DynamoExpression"/> representing the condition that must be met for the update to proceed.</param>
    /// <param name="token">A <see cref="CancellationToken"/> to observe while waiting for the task to complete.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> indicating the success or failure of the update operation with <see cref="Unit"/> as the result type.
    /// </returns>
    protected async Task<Result<Unit>> UpdateAsync(
        Dictionary<string, AttributeValue> key,
        DynamoExpression update,
        DynamoExpression? condition = null,
        CancellationToken token = default)
    {
        UpdateItemRequest request = new UpdateItemRequest
        {
            Key = key,
            TableName = context.GetTargetTable<T>().TableName,
            UpdateExpression = update.Expression,
            ConditionExpression = condition?.Expression,
            ExpressionAttributeNames = update.AttributeNames,
            ExpressionAttributeValues = update.AttributeValues,
        };

        if (condition != null)
        {
            foreach (var kv in condition.AttributeNames)
                request.ExpressionAttributeNames[kv.Key] = kv.Value;

            foreach (var kv in condition.AttributeValues)
                request.ExpressionAttributeValues[kv.Key] = kv.Value;
        }

        try
        {
            UpdateItemResponse updateItemResponse = await client.UpdateItemAsync(request, cancellationToken: token);

            return Result.Success(Unit.Value);
        }
        catch (Exception e)
        {
            return Result.Failure<Unit>(HandleError(e));
        }
    }

    /// <summary>
    /// Queries a GSI or LSI using a key condition expression. Non-key attribute conditions must be
    /// placed in <see cref="DynamoExpression.FilterExpression"/>; putting them in
    /// <see cref="DynamoExpression.Expression"/> causes DynamoDB to reject the request with
    /// "Query key condition not supported".
    /// </summary>
    protected async Task<Result<List<T>>> QueryIndexAsync(
        DynamoExpression expression,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(expression.Expression))
        {
            logger.LogWarning(
                "QueryIndexAsync called with empty KeyConditionExpression for entity {EntityType} on index {IndexName}",
                typeof(T).Name, expression.IndexName);
            return Result.Failure<List<T>>(GenericPersistenceErrors.InvalidKeyCondition);
        }

        try
        {
            QueryRequest request = new()
            {
                IndexName = expression.IndexName,
                TableName = context.GetTargetTable<T>().TableName,
                KeyConditionExpression = expression.Expression,
                FilterExpression = expression.FilterExpression,
                ExpressionAttributeNames = expression.AttributeNames,
                ExpressionAttributeValues = expression.AttributeValues,
            };

            QueryResponse response = await client.QueryAsync(request, cancellationToken);
            List<T> items = response.Items
                .Select(Document.FromAttributeMap)
                .Select(context.FromDocument<T>)
                .ToList();

            logger.LogInformation(
                "QueryIndexAsync returned {Count} item(s) for entity {EntityType} on index {IndexName}",
                items.Count, typeof(T).Name, expression.IndexName);

            return Result.Success(items);
        }
        catch (Exception e)
        {
            return Result.Failure<List<T>>(HandleError(e));
        }
    }

    /// <summary>
    /// Performs a full-table scan with an optional filter expression. Use when no valid key
    /// condition exists for the required query (e.g. range queries on non-sort-key attributes).
    /// Note: scans consume read capacity proportional to table size; prefer GSI queries when possible.
    /// </summary>
    protected async Task<Result<List<T>>> ScanWithFilterAsync(
        DynamoExpression filter,
        CancellationToken cancellationToken)
    {
        try
        {
            List<T> items = [];
            Dictionary<string, AttributeValue>? lastEvaluatedKey = null;
            do
            {
                ScanRequest request = new()
                {
                    TableName = context.GetTargetTable<T>().TableName,
                    FilterExpression = filter.Expression,
                    ExpressionAttributeNames = filter.AttributeNames.Count > 0 ? filter.AttributeNames : null,
                    ExpressionAttributeValues = filter.AttributeValues.Count > 0 ? filter.AttributeValues : null,
                    ExclusiveStartKey = lastEvaluatedKey,
                };

                ScanResponse response = await client.ScanAsync(request, cancellationToken);
                items.AddRange(response.Items
                    .Select(Document.FromAttributeMap)
                    .Select(context.FromDocument<T>));
                lastEvaluatedKey = response.LastEvaluatedKey;
            } while (lastEvaluatedKey is { Count: > 0 });

            logger.LogInformation(
                "ScanWithFilterAsync returned {Count} item(s) for entity {EntityType}",
                items.Count, typeof(T).Name);

            return Result.Success(items);
        }
        catch (Exception e)
        {
            return Result.Failure<List<T>>(HandleError(e));
        }
    }

    /// <summary>
    /// Retrieves all entities of type T from the DynamoDB table.
    /// </summary>
    /// <returns>
    /// A <see cref="Result{IEnumerable{T}}"/> containing a collection of all entities if the operation is successful,
    /// or a failure result with an error message if an error occurs.
    /// </returns>
    protected async Task<Result<IEnumerable<T>>> GetAll(CancellationToken cancellationToken)
    {
        try
        {
            IAsyncSearch<T> asyncSearch = context.ScanAsync<T>(Enumerable.Empty<ScanCondition>());
            List<T> models = await asyncSearch.GetRemainingAsync(cancellationToken);
            return models;
        }
        catch (Exception e)
        {
            return Result.Failure<IEnumerable<T>>(HandleError(e));
        }
    }

    /// <summary>
    /// Reads one bounded DynamoDB scan page without materializing the rest of the table.
    /// </summary>
    /// <param name="limit">The maximum number of items DynamoDB evaluates for this request.</param>
    /// <param name="exclusiveStartKey">The key returned by the preceding scan page, if any.</param>
    /// <param name="cancellationToken">A token that cancels the scan.</param>
    /// <returns>The items returned by this page and DynamoDB's next key, even when the page is empty.</returns>
    protected async Task<Result<DynamoScanPage<T>>> ScanPageAsync(
        int limit,
        Dictionary<string, AttributeValue>? exclusiveStartKey,
        CancellationToken cancellationToken)
    {
        try
        {
            ScanRequest request = new()
            {
                TableName = context.GetTargetTable<T>().TableName,
                Limit = limit,
                ExclusiveStartKey = exclusiveStartKey
            };

            ScanResponse response = await client.ScanAsync(request, cancellationToken);
            List<T> items = response.Items
                .Select(Document.FromAttributeMap)
                .Select(context.FromDocument<T>)
                .ToList();
            Dictionary<string, AttributeValue>? lastEvaluatedKey =
                response.LastEvaluatedKey is { Count: > 0 } ? response.LastEvaluatedKey : null;

            logger.LogInformation(
                "ScanPageAsync returned {Count} item(s) for entity {EntityType}; has continuation key: {HasContinuationKey}",
                items.Count,
                typeof(T).Name,
                lastEvaluatedKey is not null);

            return Result.Success(new DynamoScanPage<T>(items, lastEvaluatedKey));
        }
        catch (Exception e)
        {
            return Result.Failure<DynamoScanPage<T>>(HandleError(e));
        }
    }

    /// <summary>
    /// Handles an exception that occurs during execution of repository operations.
    /// </summary>
    /// <param name="ex">The exception to be handled.</param>
    private string HandleError(Exception ex)
    {
        logger.LogError(ex, "Error occurred while executing repository operation");
        return ex switch
        {
            ProvisionedThroughputExceededException => GenericPersistenceErrors.ProvisionedThroughputExceeded,
            ResourceNotFoundException => GenericPersistenceErrors.ResourceNotFound,
            ConditionalCheckFailedException => GenericPersistenceErrors.ConditionalCheckFailed,
            _ => GenericPersistenceErrors.GeneralError
        };
    }
}
