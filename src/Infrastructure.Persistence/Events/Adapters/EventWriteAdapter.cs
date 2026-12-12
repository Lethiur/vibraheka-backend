using System.Globalization;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Infrastructure.Persistence.Events.Models;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Events.Ports.Out;
using VibraHeka.Domain.Events.Entities;

namespace Infrastructure.Persistence.Events.Adapters;

/// <summary>
/// DynamoDB transactional write adapter for event updates.
/// </summary>
public sealed class EventWriteAdapter(IDynamoDBContext context) : IEventWritePort
{
    public ITransactionalWriteOperation UpdateEvent(EventEntity eventEntity)
    {
        ITransactWrite<EventDBModel> transaction = context.CreateTransactWrite<EventDBModel>();
        Expression updateExpression = new()
        {
            ExpressionStatement =
                "SET #name = :name, #description = :description, #eventDateUtc = :eventDateUtc, #duration = :duration, #eventTimezone = :eventTimezone, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#name"] = nameof(EventDBModel.Name),
                ["#description"] = nameof(EventDBModel.Description),
                ["#eventDateUtc"] = nameof(EventDBModel.EventDateUtc),
                ["#duration"] = nameof(EventDBModel.Duration),
                ["#eventTimezone"] = nameof(EventDBModel.EventTimezone),
                ["#lastModified"] = nameof(EventDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(EventDBModel.LastModifiedBy)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [":name"] = new Primitive(eventEntity.Name),
                [":description"] = new Primitive(eventEntity.Description),
                [":eventDateUtc"] = new Primitive(eventEntity.EventDateUtc.ToString("O", CultureInfo.InvariantCulture)),
                [":duration"] = new Primitive(eventEntity.Duration.ToString(CultureInfo.InvariantCulture), true),
                [":eventTimezone"] = new Primitive(eventEntity.EventTimezone),
                [":lastModified"] = new Primitive(eventEntity.LastModified.ToString("O", CultureInfo.InvariantCulture)),
                [":lastModifiedBy"] = new Primitive(eventEntity.LastModifiedBy ?? string.Empty)
            }
        };
        Expression conditionExpression = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(EventDBModel.EventID)
            }
        };

        transaction.AddSaveItem(
            hashKey: eventEntity.EventID,
            conditionExpression: conditionExpression,
            updateExpression: updateExpression);
        return new DynamoTransactionalWriteOperation(transaction);
    }
}
