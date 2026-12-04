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

public class RecordingRepository(
    IDynamoDBContext context,
    IAmazonDynamoDB client,
    RecordingEntityMapper mapper,
    ILogger<RecordingRepository> logger)
    : GenericDynamoRepository<RecordingDBModel>(context, client, logger), IRecordingRepository
{
    public Task<Result<string>> SaveRecording(RecordingEntity recording, CancellationToken cancellationToken)
    {
        return Save(mapper.FromDomain(recording), cancellationToken)
            .Map(_ => recording.RecordingID)
            .MapError(_ => RecordingErrors.PersistenceFailed);
    }

    public async Task<Result<IEnumerable<RecordingEntity>>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await GetAll(cancellationToken)
            .Map(models => models.Select(mapper.FromDbModel))
            .MapError(_ => RecordingErrors.PersistenceFailed);
    }

    public async Task<Result<RecordingEntity>> GetByIdAsync(string recordingId, CancellationToken cancellationToken)
    {
        return await FindByID(recordingId, cancellationToken)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? RecordingErrors.NotFound
                : RecordingErrors.PersistenceFailed)
            .Map(mapper.FromDbModel);
    }

    public async Task<Result> DeleteRecordingAsync(RecordingEntity recording, CancellationToken cancellationToken)
    {
        RecordingDBModel model = mapper.FromDomain(recording);
        Result<Unit> result = await Delete(model, cancellationToken);
        return result.IsSuccess ? Result.Success() : Result.Failure(RecordingErrors.DeleteFailed);
    }

    public Task<Result<Unit>> DeactivateRecording(string recordingId, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(RecordingDBModel.Id), new AttributeValue { S = recordingId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = "IsActive" },
            AttributeValues = { { ":status", new AttributeValue { N = "0" } } }
        };

        return UpdateAsync(key, update, null, cancellationToken)
            .MapError(_ => RecordingErrors.PersistenceFailed);
    }

    public Task<Result<Unit>> ActivateRecording(string recordingId, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(RecordingDBModel.Id), new AttributeValue { S = recordingId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = "IsActive" },
            AttributeValues = { { ":status", new AttributeValue { N = "1" } } }
        };

        return UpdateAsync(key, update, null, cancellationToken)
            .MapError(_ => RecordingErrors.PersistenceFailed);
    }

    public Task<Result<Unit>> UpdateRecordingAsync(RecordingEntity recording, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(RecordingDBModel.Id), new AttributeValue { S = recording.RecordingID } }
        };

        DynamoExpression update = new()
        {
            Expression =
                "set #name = :name, #description = :description, #tier = :tier, #recordingType = :recordingType, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            AttributeNames =
            {
                ["#name"] = nameof(RecordingDBModel.Name),
                ["#description"] = nameof(RecordingDBModel.Description),
                ["#tier"] = nameof(RecordingDBModel.Tier),
                ["#recordingType"] = nameof(RecordingDBModel.RecordingType),
                ["#lastModified"] = nameof(RecordingDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(RecordingDBModel.LastModifiedBy)
            },
            AttributeValues =
            {
                { ":name", new AttributeValue { S = recording.Name } },
                { ":description", new AttributeValue { S = recording.Description } },
                { ":tier", new AttributeValue { S = recording.Tier.ToString() } },
                { ":recordingType", new AttributeValue { S = recording.RecordingType.ToString() } },
                { ":lastModified", new AttributeValue { S = recording.LastModified.ToString("O", CultureInfo.InvariantCulture) } },
                { ":lastModifiedBy", new AttributeValue { S = recording.LastModifiedBy ?? string.Empty } }
            }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(RecordingDBModel.Id) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? RecordingErrors.NotFound
                : RecordingErrors.PersistenceFailed);
    }
}
