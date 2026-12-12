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
/// DynamoDB transactional write adapter for recordings.
/// </summary>
public sealed class RecordingWriteAdapter(
    RecordingEntityMapper mapper,
    IDynamoDBContext context) : IRecordingWritePort
{
    public ITransactionalWriteOperation CreateRecording(RecordingEntity recording)
    {
        RecordingDBModel model = mapper.FromDomain(recording);
        ITransactWrite<RecordingDBModel> transaction = context.CreateTransactWrite<RecordingDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation UpdateRecording(RecordingEntity recording)
    {
        ITransactWrite<RecordingDBModel> transaction = context.CreateTransactWrite<RecordingDBModel>();
        Expression updateExpression = new()
        {
            ExpressionStatement =
                "SET #name = :name, #description = :description, #tier = :tier, #recordingType = :recordingType, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#name"] = nameof(RecordingDBModel.Name),
                ["#description"] = nameof(RecordingDBModel.Description),
                ["#tier"] = nameof(RecordingDBModel.Tier),
                ["#recordingType"] = nameof(RecordingDBModel.RecordingType),
                ["#lastModified"] = nameof(RecordingDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(RecordingDBModel.LastModifiedBy)
            },
            ExpressionAttributeValues = new Dictionary<string, DynamoDBEntry>
            {
                [":name"] = new Primitive(recording.Name),
                [":description"] = new Primitive(recording.Description),
                [":tier"] = new Primitive(recording.Tier.ToString()),
                [":recordingType"] = new Primitive(recording.RecordingType.ToString()),
                [":lastModified"] = new Primitive(recording.LastModified.ToString("O", CultureInfo.InvariantCulture)),
                [":lastModifiedBy"] = new Primitive(recording.LastModifiedBy ?? string.Empty)
            }
        };
        Expression conditionExpression = new()
        {
            ExpressionStatement = "attribute_exists(#pk)",
            ExpressionAttributeNames = new Dictionary<string, string>
            {
                ["#pk"] = nameof(RecordingDBModel.Id)
            }
        };

        transaction.AddSaveItem(
            hashKey: recording.RecordingID,
            conditionExpression: conditionExpression,
            updateExpression: updateExpression);
        return new DynamoTransactionalWriteOperation(transaction);
    }
}
