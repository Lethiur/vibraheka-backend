using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Adapters;

public class SellableItemPriceWriteAdapter(
    SellableItemPriceEntityMapper Mapper,
    IDynamoDBContext Context) : ISellableItemPriceWritePort
{
    public ITransactionalWriteOperation CreateSellableItemPrice(SellableItemPriceEntity price)
    {
        SellableItemPriceDBModel model = Mapper.FromDomain(price);
        ITransactWrite<SellableItemPriceDBModel> transaction =
            Context.CreateTransactWrite<SellableItemPriceDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation DeactivatePrice(SellableItemPriceEntity price)
    {
        return CreateUpdateIsActiveOperation(price.SellableItemPriceID, isActive: false);
    }

    public ITransactionalWriteOperation ActivatePrice(string sellableItemPrice)
    {
        return CreateUpdateIsActiveOperation(sellableItemPrice, isActive: true);
    }

    private DynamoTransactionalWriteOperation CreateUpdateIsActiveOperation(string sellableItemPriceId, bool isActive)
    {
        ITransactWrite<SellableItemPriceDBModel> transaction =
            Context.CreateTransactWrite<SellableItemPriceDBModel>();

        string valuePlaceholder = isActive ? ":true" : ":false";
        Expression expression = new()
        {
            ExpressionStatement = $"SET #isActive = {valuePlaceholder}",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#isActive"] = nameof(SellableItemPriceDBModel.IsActive)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [valuePlaceholder] = new Primitive(isActive ? "1" : "0", true)
            }
        };

        Expression condition = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(SellableItemPriceDBModel.SellableItemPriceID)
            }
        };

        transaction.AddSaveItem(hashKey: sellableItemPriceId, conditionExpression: condition, updateExpression: expression);

        return new DynamoTransactionalWriteOperation(transaction);
    }
}
