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
/// DynamoDB transactional write adapter for catalog bundles.
/// </summary>
public sealed class BundleWriteAdapter(
    BundleEntityMapper mapper,
    IDynamoDBContext context) : IBundleWritePort
{
    public ITransactionalWriteOperation CreateBundle(BundleEntity bundle)
    {
        BundleDBModel model = mapper.FromDomain(bundle);
        ITransactWrite<BundleDBModel> transaction =
            context.CreateTransactWrite<BundleDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation UpdateBundle(BundleEntity bundle)
    {
        ITransactWrite<BundleDBModel> transaction = context.CreateTransactWrite<BundleDBModel>();
        Expression updateExpression = new()
        {
            ExpressionStatement =
                "SET #name = :name, #description = :description, #items = :items, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#name"] = nameof(BundleDBModel.Name),
                ["#description"] = nameof(BundleDBModel.Description),
                ["#items"] = nameof(BundleDBModel.Items),
                ["#lastModified"] = nameof(BundleDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(BundleDBModel.LastModifiedBy)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [":name"] = new Primitive(bundle.Name),
                [":description"] = new Primitive(bundle.Description),
                [":items"] = BuildItemsList(bundle.Items),
                [":lastModified"] = new Primitive(bundle.LastModified.ToString("O", CultureInfo.InvariantCulture)),
                [":lastModifiedBy"] = new Primitive(bundle.LastModifiedBy ?? string.Empty)
            }
        };
        Expression conditionExpression = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(BundleDBModel.BundleID)
            }
        };

        transaction.AddSaveItem(
            hashKey: bundle.BundleID,
            conditionExpression: conditionExpression,
            updateExpression: updateExpression);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    private static DynamoDBList BuildItemsList(IEnumerable<BundleItemEntity> items)
    {
        DynamoDBList list = new();
        foreach (BundleItemEntity item in items)
        {
            Document doc = new()
            {
                [nameof(BundleItemDBModel.BundleItemID)] = new Primitive(item.BundleItemID),
                [nameof(BundleItemDBModel.BundleID)] = new Primitive(item.BundleID),
                [nameof(BundleItemDBModel.ReferenceID)] = new Primitive(item.ReferenceID),
                [nameof(BundleItemDBModel.ProductType)] = new Primitive(item.ProductType.ToString()),
                [nameof(BundleItemDBModel.Quantity)] =
                    new Primitive(item.Quantity.ToString(CultureInfo.InvariantCulture), true),
                [nameof(BundleItemDBModel.Created)] = ToDateTimeOffsetEntry(item.Created),
                [nameof(BundleItemDBModel.CreatedBy)] = new Primitive(item.CreatedBy ?? string.Empty),
                [nameof(BundleItemDBModel.LastModified)] = ToDateTimeOffsetEntry(item.LastModified),
                [nameof(BundleItemDBModel.LastModifiedBy)] = new Primitive(item.LastModifiedBy ?? string.Empty)
            };
            list.Add(doc);
        }

        return list;
    }

    private static DynamoDBEntry ToDateTimeOffsetEntry(DateTimeOffset value) =>
        value != DateTimeOffset.MinValue
            ? new Primitive(value.ToString("O", CultureInfo.InvariantCulture))
            : new DynamoDBNull();
}
