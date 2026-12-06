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
using VibraHeka.Infrastructure;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace Infrastructure.Persistence.Catalog.Repositories;

public class BundleRepository(
    IDynamoDBContext context,
    IAmazonDynamoDB client,
    BundleEntityMapper mapper,
    ILogger<BundleRepository> logger)
    : GenericDynamoRepository<BundleDBModel>(context, client, logger)
{
    public Task<Result<BundleEntity>> SaveAsync(BundleEntity bundle, CancellationToken cancellationToken)
    {
        return Save(mapper.FromDomain(bundle), cancellationToken)
            .Map(_ => bundle);
    }

    public Task<Result<Unit>> DeleteAsync(string bundleId, CancellationToken cancellationToken) =>
        Delete(new BundleDBModel { BundleID = bundleId }, cancellationToken);

    public Task<Result<IEnumerable<BundleEntity>>> GetAllAsync(CancellationToken cancellationToken)
    {
        return GetAll(cancellationToken)
            .Map(items => items.Select(mapper.ToDomain));
    }

    public Task<Result<BundleEntity>> GetByIdAsync(string bundleId, CancellationToken cancellationToken)
    {
        return FindByID(bundleId, cancellationToken)
            .Map(mapper.ToDomain)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.BundleNotFound
                : error);
    }

    public Task<Result<Unit>> ActivateBundleAsync(string bundleId, CancellationToken cancellationToken) =>
        UpdateVisibilityAsync(bundleId, isActive: true, cancellationToken);

    public Task<Result<Unit>> DeactivateBundleAsync(string bundleId, CancellationToken cancellationToken) =>
        UpdateVisibilityAsync(bundleId, isActive: false, cancellationToken);

    public Task<Result<Unit>> UpdateBundleAsync(BundleEntity bundle, CancellationToken cancellationToken)
    {
        return Save(mapper.FromDomain(bundle), cancellationToken)
            .MapError(_ => CatalogErrors.FailedToUpdateProduct);
    }

    private Task<Result<Unit>> UpdateVisibilityAsync(string bundleId, bool isActive, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(BundleDBModel.BundleID), new AttributeValue { S = bundleId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = nameof(BundleDBModel.IsActive) },
            AttributeValues = { { ":status", new AttributeValue { N = isActive ? "1" : "0" } } }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(BundleDBModel.BundleID) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.BundleNotFound
                : CatalogErrors.FailedToUpdateProductVisibility);
    }
}
