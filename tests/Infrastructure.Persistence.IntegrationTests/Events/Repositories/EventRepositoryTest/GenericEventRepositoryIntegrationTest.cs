using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Events.Mappers;
using Infrastructure.Persistence.Events.Models;
using Infrastructure.Persistence.Events.Repositories;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Enums;

namespace Infrastructure.Persistence.IntegrationTests.Events.Repositories.EventRepositoryTest;

public abstract class GenericEventRepositoryIntegrationTest : TestBase
{
    protected EventRepository EventRepository = default!;
    protected IDynamoDBContext DynamoContext = default!;
    protected ILogger<EventRepository> Logger = default!;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        base.OneTimeSetUp();
        Logger = CreateTestLogger<EventRepository>();
        DynamoContext = CreateDynamoDBContext();
        EventRepository = new EventRepository(
            DynamoContext,
            _client,
            new EventEntityMapper(),
            Logger);
    }

    [OneTimeTearDown]
    public void OneTimeTearDownContext()
    {
        DynamoContext.Dispose();
    }

    protected async Task CleanupEventAsync(string eventId)
    {
        try
        {
            await DynamoContext.DeleteAsync<EventDBModel>(eventId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: Could not cleanup Event {eventId}: {ex.Message}");
        }
    }

    protected EventEntity BuildValidEventEntity(string? eventId = null) => new()
    {
        EventID = eventId ?? Guid.NewGuid().ToString(),
        Name = $"Evento Integracion {_faker.Random.AlphaNumeric(6)}",
        Description = _faker.Lorem.Sentence(),
        EventDateUtc = DateTimeOffset.UtcNow.AddDays(5),
        Duration = 60,
        EventTimezone = "Europe/Madrid",
        EventPassword = "Test123456",
        EventLink = "https://zoom.us/j/123456789",
        Status = EventStatus.Ready,
        IsActive = true,
        Created = DateTimeOffset.UtcNow,
        CreatedBy = "integration-test",
        LastModified = DateTimeOffset.UtcNow,
        LastModifiedBy = "integration-test",
    };
}
