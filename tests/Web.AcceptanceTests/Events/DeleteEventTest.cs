using System.ComponentModel;
using System.Net;
using CSharpFunctionalExtensions;
using NUnit.Framework;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Web.AcceptanceTests.Events;

/// <summary>
/// Acceptance tests for DELETE /api/v1/events/admin/{eventId}.
/// Verifies both HTTP responses and persistence state directly in DynamoDB.
/// </summary>
[TestFixture]
public sealed class DeleteEventTest : GenericEventsAcceptanceTest
{
    [Test]
    [DisplayName("Should return 401 when no authentication token is provided")]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        RemoveAuthHeader();

        await PerformCallAndExpectStatusCode(
            () => InvokeDeleteEventEndpoint(Guid.NewGuid()),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    [DisplayName("Should return 400 with EV-004 when eventId is empty GUID")]
    public async Task ShouldReturn400WithInvalidEventIdWhenEventIdIsEmptyGuid()
    {
        await AuthenticateAsNewAdmin();

        await PerformCallAndExpectError(
            () => InvokeDeleteEventEndpoint(Guid.Empty),
            EventErrors.InvalidEventId);
    }

    [Test]
    [DisplayName("Should return 404 when event does not exist in DynamoDB")]
    public async Task ShouldReturn404WhenEventDoesNotExist()
    {
        await AuthenticateAsNewAdmin();

        await PerformCallAndExpectStatusCode(
            () => InvokeDeleteEventEndpoint(Guid.NewGuid()),
            HttpStatusCode.NotFound);
    }

    [Test]
    [DisplayName("Should return 204 NoContent and remove the event from DynamoDB when deleted by an admin")]
    public async Task ShouldReturn204AndRemoveEventFromDynamoDbWhenDeletedByAdmin()
    {
        // Given: an authenticated admin and an event persisted in DynamoDB
        await AuthenticateAsNewAdmin();
        EventEntity seededEvent = await SeedEventInDynamoAsync();

        // Confirm it exists in DynamoDB before deleting
        Result<EventEntity> beforeDelete = await GetEventFromDynamoAsync(seededEvent.EventID);
        Assert.That(beforeDelete.IsSuccess, Is.True);

        // When: calling DELETE /api/v1/events/admin/{eventId}
        await PerformCallAndExpectStatusCode(
            () => InvokeDeleteEventEndpoint(Guid.Parse(seededEvent.EventID)),
            HttpStatusCode.NoContent);

        // Then: the event is no longer present in DynamoDB
        Result<EventEntity> afterDelete = await GetEventFromDynamoAsync(seededEvent.EventID);
        Assert.That(afterDelete.IsFailure, Is.True);
        Assert.That(afterDelete.Error, Is.EqualTo(EventErrors.EventNotFound));
    }
}
