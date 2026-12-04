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
using VibraHeka.Infrastructure;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace Infrastructure.Persistence.Catalog.Repositories;

public class SubscriptionPlanRepository(
    IAmazonDynamoDB client,
    IDynamoDBContext context,
    SubscriptionPlanEntityMapper mapper,
    ILogger<SubscriptionPlanRepository> logger)
    : GenericDynamoRepository<SubscriptionPlanDBModel>(context, client, logger), ISubscriptionPlanRepository
{
    public Task<Result<Unit>> DeActivateSubscriptionPlanAsync(string subscriptionPlanId,
        CancellationToken cancellationToken)
    {
        return UpdateVisibilityAsync(subscriptionPlanId, isActive: false, cancellationToken);
    }

    public Task<Result<Unit>> ActivateSubscriptionPlanAsync(string subscriptionPlanId,
        CancellationToken cancellationToken)
    {
        return UpdateVisibilityAsync(subscriptionPlanId, isActive: true, cancellationToken);
    }

    public Task<Result<IEnumerable<SubscriptionPlanEntity>>> GetAllAsync(CancellationToken cancellationToken)
    {
        return GetAll(cancellationToken)
            .Map(models => models.Select(mapper.ToDomain))
            .MapError(_ => CatalogErrors.FailedToQuerySubscriptionPlans);
    }

    public Task<Result<SubscriptionPlanEntity>> SaveSubscriptionPlanAsync(SubscriptionPlanEntity entity, CancellationToken cancellationToken)
    {
        return Save(mapper.FromDomain(entity), cancellationToken)
            .Map(_ => entity)
            .MapError(_ => CatalogErrors.FailedToSaveSubscriptionPlan);
    }

    public Task<Result<SubscriptionPlanEntity>> GetByIdAsync(string subscriptionPlanId, CancellationToken cancellationToken)
    {
        return FindByID(subscriptionPlanId, cancellationToken)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SubscriptionPlanNotFound
                : CatalogErrors.FailedToQuerySubscriptionPlans)
            .Map(mapper.ToDomain);
    }

    public Task<Result<Unit>> UpdateSubscriptionPlanAsync(SubscriptionPlanEntity entity, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(SubscriptionPlanDBModel.SubscriptionPlanID), new AttributeValue { S = entity.SubscriptionPlanID } }
        };

        DynamoExpression update = new()
        {
            Expression =
                "set #name = :name, #description = :description, #includesFullCatalog = :includesFullCatalog, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            AttributeNames =
            {
                ["#name"] = nameof(SubscriptionPlanDBModel.Name),
                ["#description"] = nameof(SubscriptionPlanDBModel.Description),
                ["#includesFullCatalog"] = nameof(SubscriptionPlanDBModel.IncludesFullCatalog),
                ["#lastModified"] = nameof(SubscriptionPlanDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(SubscriptionPlanDBModel.LastModifiedBy)
            },
            AttributeValues =
            {
                { ":name", new AttributeValue { S = entity.Name } },
                { ":description", new AttributeValue { S = entity.Description } },
                { ":includesFullCatalog", new AttributeValue { N = entity.IncludesFullCatalog ? "1" : "0" } },
                { ":lastModified", new AttributeValue { S = entity.LastModified.ToString("O", CultureInfo.InvariantCulture) } },
                { ":lastModifiedBy", new AttributeValue { S = entity.LastModifiedBy ?? string.Empty } }
            }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(SubscriptionPlanDBModel.SubscriptionPlanID) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SubscriptionPlanNotFound
                : CatalogErrors.FailedToUpdateProduct);
    }

    private Task<Result<Unit>> UpdateVisibilityAsync(string subscriptionPlanId, bool isActive,
        CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(SubscriptionPlanDBModel.SubscriptionPlanID), new AttributeValue { S = subscriptionPlanId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = "IsActive" },
            AttributeValues = { { ":status", new AttributeValue { N = isActive ? "1" : "0" } } }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(SubscriptionPlanDBModel.SubscriptionPlanID) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? CatalogErrors.SubscriptionPlanNotFound
                : CatalogErrors.FailedToUpdateProductVisibility);
    }
}
