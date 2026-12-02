using CSharpFunctionalExtensions;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Enums;
using VibraHeka.Domain.Events.Ports.Out;
using VibraHeka.Web.AcceptanceTests.Generic;

namespace VibraHeka.Web.AcceptanceTests.Events;

public class GenericEventsAcceptanceTest : GenericAcceptanceTest<VibraHekaProgram>
{
    protected const string AdminEventsEndpoint = "/api/v1/events/admin";

    protected Task<HttpResponseMessage> InvokeDeleteEventEndpoint(Guid eventId)
    {
        return Client.DeleteAsync($"{AdminEventsEndpoint}/{eventId}");
    }

    protected async Task<EventEntity> SeedEventInDynamoAsync()
    {
        IEventRepositoryPort repository = GetObjectFromFactory<IEventRepositoryPort>();

        EventEntity entity = new()
        {
            EventID = Guid.NewGuid().ToString(),
            Name = $"Event Acceptance {Guid.NewGuid():N}"[..30],
            Description = "Event seeded for delete acceptance test",
            EventDateUtc = DateTimeOffset.UtcNow.AddDays(7),
            Duration = 60,
            EventTimezone = "Europe/Madrid",
            EventPassword = "Test123456",
            EventLink = "https://zoom.us/j/123456789",
            Status = EventStatus.Ready,
            IsActive = true,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = "acceptance-test",
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "acceptance-test",
        };

        Result<EventEntity> saved = await repository.SaveEventAsync(entity, CancellationToken.None);
        if (saved.IsFailure)
        {
            throw new InvalidOperationException($"Failed to seed event in DynamoDB: {saved.Error}");
        }

        return saved.Value;
    }

    protected Task<Result<EventEntity>> GetEventFromDynamoAsync(string eventId)
    {
        IEventRepositoryPort repository = GetObjectFromFactory<IEventRepositoryPort>();
        return repository.GetEventByIdAsync(eventId, CancellationToken.None);
    }
}
