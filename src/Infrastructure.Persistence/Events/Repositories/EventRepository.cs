using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Events.Mappers;
using Infrastructure.Persistence.Events.Models;
using MediatR;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Infrastructure;
using VibraHeka.Infrastructure.Exceptions;
using VibraHeka.Infrastructure.Persistence.Repository;

namespace Infrastructure.Persistence.Events.Repositories;

public class EventRepository(
    IDynamoDBContext context,
    IAmazonDynamoDB client,
    EventEntityMapper mapper,
    ILogger<EventRepository> logger)
    : GenericDynamoRepository<EventDBModel>(context, client, logger)
{
    public Task<Result<EventEntity>> SaveEventAsync(EventEntity entity, CancellationToken cancellationToken)
    {
        return Save(mapper.FromDomain(entity), cancellationToken)
            .Map(_ => entity)
            .MapError(_ => EventErrors.FailedToSaveEvent);
    }

    public Task<Result<Unit>> DeactivateEventAsync(string eventId, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(EventEntity.EventID), new AttributeValue { S = eventId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = "IsActive" },
            AttributeValues = { { ":status", new AttributeValue { N = "0" } } }
        };

        return UpdateAsync(key, update, null, cancellationToken)
            .MapError(_ => EventErrors.FailedToUpdateEvent);
    }

    public Task<Result<Unit>> ActivateEventAsync(string eventId, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(EventEntity.EventID), new AttributeValue { S = eventId } }
        };

        DynamoExpression update = new()
        {
            Expression = "set #status = :status",
            AttributeNames = { ["#status"] = "IsActive" },
            AttributeValues = { { ":status", new AttributeValue { N = "1" } } }
        };

        return UpdateAsync(key, update, null, cancellationToken)
            .MapError(_ => EventErrors.FailedToUpdateEvent);
    }

    public Task<Result<List<EventEntity>>> GetEventsFromDateAsync(DateTimeOffset startDate, DateTimeOffset endDate,
        CancellationToken cancellationToken)
    {
        // "EventsByDate-Index" has EventDateUtc as its GSI partition key.
        // DynamoDB only allows equality (=) on partition keys inside KeyConditionExpression;
        // using BETWEEN there triggers "Query key condition not supported".
        // A date-range filter on a partition key requires a full-table scan with FilterExpression.
        DynamoExpression filter = new()
        {
            Expression = "#EventDate BETWEEN :startDate AND :endDate",
            AttributeNames = new Dictionary<string, string> { { "#EventDate", "EventDateUtc" } },
            AttributeValues = new Dictionary<string, AttributeValue>
            {
                { ":startDate", new AttributeValue { S = startDate.ToString("O", CultureInfo.InvariantCulture) } },
                { ":endDate", new AttributeValue { S = endDate.ToString("O", CultureInfo.InvariantCulture) } },
            },
        };

        return ScanWithFilterAsync(filter, cancellationToken)
            .Map(list => list.Select(mapper.ToDomain).ToList())
            .MapError(_ => EventErrors.FailedToQueryEvents);
    }

    public Task<Result<EventEntity>> GetEventByIdAsync(string eventId, CancellationToken cancellationToken)
    {
        return FindByID(eventId, cancellationToken)
            .Map(mapper.ToDomain)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound
                ? EventErrors.EventNotFound
                : EventErrors.FailedToQueryEvents);
    }

    public Task<Result<Unit>> DeleteEventAsync(string eventId, CancellationToken cancellationToken)
    {
        return FindByID(eventId, cancellationToken)
            .MapError(error => error == GenericPersistenceErrors.NoRecordsFound ? EventErrors.EventNotFound : error)
            .Bind(model => Delete(model, cancellationToken))
            .MapError(error => error == EventErrors.EventNotFound ? error : EventErrors.FailedToDeleteEvent);
    }

    public Task<Result<Unit>> UpdateEventAsync(EventEntity eventEntity, CancellationToken cancellationToken)
    {
        Dictionary<string, AttributeValue> key = new()
        {
            { nameof(EventDBModel.EventID), new AttributeValue { S = eventEntity.EventID } }
        };

        DynamoExpression update = new()
        {
            Expression =
                "set #name = :name, #description = :description, #eventDateUtc = :eventDateUtc, #duration = :duration, #eventTimezone = :eventTimezone, #lastModified = :lastModified, #lastModifiedBy = :lastModifiedBy",
            AttributeNames =
            {
                ["#name"] = nameof(EventDBModel.Name),
                ["#description"] = nameof(EventDBModel.Description),
                ["#eventDateUtc"] = nameof(EventDBModel.EventDateUtc),
                ["#duration"] = nameof(EventDBModel.Duration),
                ["#eventTimezone"] = nameof(EventDBModel.EventTimezone),
                ["#lastModified"] = nameof(EventDBModel.LastModified),
                ["#lastModifiedBy"] = nameof(EventDBModel.LastModifiedBy)
            },
            AttributeValues =
            {
                { ":name", new AttributeValue { S = eventEntity.Name } },
                { ":description", new AttributeValue { S = eventEntity.Description } },
                { ":eventDateUtc", new AttributeValue { S = eventEntity.EventDateUtc.ToString("O", CultureInfo.InvariantCulture) } },
                { ":duration", new AttributeValue { N = eventEntity.Duration.ToString(CultureInfo.InvariantCulture) } },
                { ":eventTimezone", new AttributeValue { S = eventEntity.EventTimezone } },
                { ":lastModified", new AttributeValue { S = eventEntity.LastModified.ToString("O", CultureInfo.InvariantCulture) } },
                { ":lastModifiedBy", new AttributeValue { S = eventEntity.LastModifiedBy ?? string.Empty } }
            }
        };

        DynamoExpression condition = new()
        {
            Expression = "attribute_exists(#pk)",
            AttributeNames = { ["#pk"] = nameof(EventDBModel.EventID) }
        };

        return UpdateAsync(key, update, condition, cancellationToken)
            .MapError(error => error is GenericPersistenceErrors.ConditionalCheckFailed
                or GenericPersistenceErrors.NoRecordsFound
                ? EventErrors.EventNotFound
                : EventErrors.FailedToUpdateEvent);
    }
}
