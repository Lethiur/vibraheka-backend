using System.ComponentModel;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.DynamoDBv2.DocumentModel;
using Amazon.DynamoDBv2.Model;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Events.Mappers;
using Infrastructure.Persistence.Events.Models;
using Infrastructure.Persistence.Events.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;

namespace VibraHeka.Infrastructure.Persistence.UnitTest.Events.Repositories.EventRepositoryTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateEventAsyncTest
{
    private Mock<IDynamoDBContext> _contextMock = default!;
    private Mock<IAmazonDynamoDB> _dynamoClientMock = default!;
    private EventRepository _repository = default!;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IDynamoDBContext>();
        _dynamoClientMock = new Mock<IAmazonDynamoDB>();
        Mock<ITable> tableMock = new();
        tableMock.Setup(t => t.TableName).Returns("Events-Records");
        _contextMock.Setup(c => c.GetTargetTable<EventDBModel>()).Returns(tableMock.Object);

        _repository = new EventRepository(
            _contextMock.Object,
            _dynamoClientMock.Object,
            new EventEntityMapper(),
            Mock.Of<ILogger<EventRepository>>());
    }

    [Test]
    [DisplayName("Should send partial UpdateItemRequest preserving ExternalMeetingId, EventLink, and IsActive")]
    public async Task ShouldSendPartialUpdateAndPreserveProtectedFields()
    {
        EventEntity entity = new()
        {
            EventID = "ev-1",
            Name = "Updated Event",
            Description = "Updated Description",
            EventDateUtc = DateTimeOffset.UtcNow.AddDays(5),
            Duration = 75,
            EventTimezone = "Europe/Madrid",
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = "admin-1"
        };

        UpdateItemRequest? capturedRequest = null;
        _dynamoClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .Callback<UpdateItemRequest, CancellationToken>((req, _) => capturedRequest = req)
            .ReturnsAsync(new UpdateItemResponse());

        Result<Unit> result = await _repository.UpdateEventAsync(entity, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedRequest, Is.Not.Null);
        Assert.That(capturedRequest!.ConditionExpression, Is.EqualTo("attribute_exists(#pk)"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("ExternalMeetingId"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("EventLink"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("EventPassword"));
        Assert.That(capturedRequest.UpdateExpression, Does.Not.Contain("IsActive"));
        Assert.That(capturedRequest.ExpressionAttributeValues[":duration"].N, Is.EqualTo("75"));
    }

    [Test]
    [DisplayName("Should return EV-001 when ConditionalCheckFailedException is thrown")]
    public async Task ShouldReturnNotFoundOnConditionalCheckFailed()
    {
        _dynamoClientMock
            .Setup(c => c.UpdateItemAsync(It.IsAny<UpdateItemRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConditionalCheckFailedException("Does not exist"));

        Result<Unit> result = await _repository.UpdateEventAsync(
            new EventEntity { EventID = "missing-ev" },
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.EventNotFound));
    }
}
