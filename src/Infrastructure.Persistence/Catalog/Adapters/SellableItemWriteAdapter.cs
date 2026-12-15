using System.Globalization;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Adapters;

public class SellableItemWriteAdapter(
    SellableItemEntityMapper Mapper,
    IDynamoDBContext Context) : ISellableItemWritePort
{
    public ITransactionalWriteOperation CreateSellableItem(SellableItemEntity product)
    {
        SellableItemDBModel model = Mapper.FromDomain(product);
        ITransactWrite<SellableItemDBModel> transaction =
            Context.CreateTransactWrite<SellableItemDBModel>();
        transaction.AddSaveItem(model);

        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation UpdateSellableItem(SellableItemEntity sellableItem)
    {
        ITransactWrite<SellableItemDBModel> transaction =
            Context.CreateTransactWrite<SellableItemDBModel>();
        Expression updateExpression = new()
        {
            ExpressionStatement = "SET #name = :name, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#name"] = nameof(SellableItemDBModel.Name),
                ["#lastModified"] = nameof(SellableItemDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(SellableItemDBModel.LastModifiedBy)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [":name"] = new Primitive(sellableItem.Name),
                [":lastModified"] = new Primitive(sellableItem.LastModified.ToString("O", CultureInfo.InvariantCulture)),
                [":lastModifiedBy"] = new Primitive(sellableItem.LastModifiedBy ?? string.Empty)
            }
        };
        Expression conditionExpression = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(SellableItemDBModel.SellableItemID)
            }
        };

        transaction.AddSaveItem(
            hashKey: sellableItem.SellableItemID,
            conditionExpression: conditionExpression,
            updateExpression: updateExpression);
        return new DynamoTransactionalWriteOperation(transaction);
    }
}
