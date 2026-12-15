using System.Globalization;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Adapters;

/// <summary>
/// DynamoDB transactional write adapter for subscription plans.
/// </summary>
public sealed class SubscriptionPlanWriteAdapter(
    SubscriptionPlanEntityMapper mapper,
    IDynamoDBContext context) : ISubscriptionPlanWritePort
{
    public ITransactionalWriteOperation CreateSubscriptionPlan(SubscriptionPlanEntity subscriptionPlan)
    {
        SubscriptionPlanDBModel model = mapper.FromDomain(subscriptionPlan);
        ITransactWrite<SubscriptionPlanDBModel> transaction = context.CreateTransactWrite<SubscriptionPlanDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation UpdateSubscriptionPlan(SubscriptionPlanEntity subscriptionPlan)
    {
        ITransactWrite<SubscriptionPlanDBModel> transaction = context.CreateTransactWrite<SubscriptionPlanDBModel>();
        Expression updateExpression = new()
        {
            ExpressionStatement =
                "SET #name = :name, #description = :description, #includesFullCatalog = :includesFullCatalog, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#name"] = nameof(SubscriptionPlanDBModel.Name),
                ["#description"] = nameof(SubscriptionPlanDBModel.Description),
                ["#includesFullCatalog"] = nameof(SubscriptionPlanDBModel.IncludesFullCatalog),
                ["#lastModified"] = nameof(SubscriptionPlanDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(SubscriptionPlanDBModel.LastModifiedBy)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [":name"] = new Primitive(subscriptionPlan.Name),
                [":description"] = new Primitive(subscriptionPlan.Description),
                [":includesFullCatalog"] = new Primitive(subscriptionPlan.IncludesFullCatalog ? "1" : "0", true),
                [":lastModified"] = new Primitive(subscriptionPlan.LastModified.ToString("O", CultureInfo.InvariantCulture)),
                [":lastModifiedBy"] = new Primitive(subscriptionPlan.LastModifiedBy ?? string.Empty)
            }
        };
        Expression conditionExpression = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(SubscriptionPlanDBModel.SubscriptionPlanID)
            }
        };

        transaction.AddSaveItem(
            hashKey: subscriptionPlan.SubscriptionPlanID,
            conditionExpression: conditionExpression,
            updateExpression: updateExpression);
        return new DynamoTransactionalWriteOperation(transaction);
    }
}
