using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;

namespace Infrastructure.Persistence.IntegrationTests.Events.Repositories.EventRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Integration")]
public sealed class EventRepositoryIntegrationTest : GenericEventRepositoryIntegrationTest
{
    private string? _lastCreatedEventId;

    [TearDown]
    public async Task TearDown()
    {
        if (_lastCreatedEventId is not null)
        {
            await CleanupEventAsync(_lastCreatedEventId);
            _lastCreatedEventId = null;
        }
    }

    [Test]
    [Description("Should save an event and retrieve it by ID from DynamoDB")]
    public async Task ShouldSaveAndGetEventByIdAsync()
    {
        EventEntity entity = BuildValidEventEntity();
        _lastCreatedEventId = entity.EventID;

        Result<EventEntity> saveResult = await EventRepository.SaveEventAsync(entity, CancellationToken.None);
        Assert.That(saveResult.IsSuccess, Is.True);

        Result<EventEntity> getResult = await EventRepository.GetEventByIdAsync(entity.EventID, CancellationToken.None);
        Assert.That(getResult.IsSuccess, Is.True);
        Assert.That(getResult.Value.EventID, Is.EqualTo(entity.EventID));
        Assert.That(getResult.Value.Name, Is.EqualTo(entity.Name));
        Assert.That(getResult.Value.IsActive, Is.True);
    }

    [Test]
    [Description("Should return EV-001 when getting a non-existent event by ID")]
    public async Task ShouldReturnEventNotFoundWhenGettingNonExistentEvent()
    {
        Result<EventEntity> result = await EventRepository.GetEventByIdAsync(Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.EventNotFound));
    }

    [Test]
    [Description("Should delete an existing event from DynamoDB and confirm it is no longer retrievable")]
    public async Task ShouldDeleteExistingEventFromDynamoDb()
    {
        EventEntity entity = BuildValidEventEntity();
        _lastCreatedEventId = entity.EventID;

        Result<EventEntity> saveResult = await EventRepository.SaveEventAsync(entity, CancellationToken.None);
        Assert.That(saveResult.IsSuccess, Is.True);

        Result<Unit> deleteResult = await EventRepository.DeleteEventAsync(entity.EventID, CancellationToken.None);
        Assert.That(deleteResult.IsSuccess, Is.True);

        Result<EventEntity> afterDelete = await EventRepository.GetEventByIdAsync(entity.EventID, CancellationToken.None);
        Assert.That(afterDelete.IsFailure, Is.True);
        Assert.That(afterDelete.Error, Is.EqualTo(EventErrors.EventNotFound));

        _lastCreatedEventId = null;
    }

    [Test]
    [Description("Should return EV-001 when deleting a non-existent event")]
    public async Task ShouldReturnEventNotFoundWhenDeletingNonExistentEvent()
    {
        Result<Unit> result = await EventRepository.DeleteEventAsync(Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.EventNotFound));
    }
}
