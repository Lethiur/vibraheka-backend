using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Events.Commands.AdminDeleteEvent;
using VibraHeka.Domain.Common.Errors;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminDeleteEvent;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminDeleteEventCommandHandlerTest
{
    private Mock<IEventRepositoryPort> _repositoryPortMock = default!;
    private Mock<ILogger<AdminDeleteEventCommandHandler>> _loggerMock = default!;
    private AdminDeleteEventCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _repositoryPortMock = new Mock<IEventRepositoryPort>();
        _loggerMock = new Mock<ILogger<AdminDeleteEventCommandHandler>>();
        _handler = new AdminDeleteEventCommandHandler(_repositoryPortMock.Object, _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should delete event when it exists in repository")]
    public async Task ShouldDeleteEventWhenEventExists()
    {
        string eventId = Guid.NewGuid().ToString();
        EventEntity entity = new() { EventID = eventId, Name = "Taller QA" };

        _repositoryPortMock
            .Setup(x => x.GetEventByIdAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Success(entity));
        _repositoryPortMock
            .Setup(x => x.DeleteEventAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(new AdminDeleteEventCommand(eventId), CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _repositoryPortMock.Verify(x => x.GetEventByIdAsync(eventId, CancellationToken.None), Times.Once);
        _repositoryPortMock.Verify(x => x.DeleteEventAsync(eventId, CancellationToken.None), Times.Once);
        _repositoryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return EV-004 when eventId is empty GUID")]
    public async Task ShouldReturnInvalidEventIdWhenEventIdIsEmptyGuid()
    {
        Result<Unit> result = await _handler.Handle(
            new AdminDeleteEventCommand(Guid.Empty.ToString()),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.InvalidEventId));
        _repositoryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return EV-001 when event does not exist")]
    public async Task ShouldReturnEventNotFoundWhenEventDoesNotExist()
    {
        string eventId = Guid.NewGuid().ToString();

        _repositoryPortMock
            .Setup(x => x.GetEventByIdAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<EventEntity>(EventErrors.EventNotFound));

        Result<Unit> result = await _handler.Handle(new AdminDeleteEventCommand(eventId), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.EventNotFound));
        _repositoryPortMock.Verify(x => x.GetEventByIdAsync(eventId, CancellationToken.None), Times.Once);
        _repositoryPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should return failure when repository delete fails")]
    public async Task ShouldReturnFailureWhenDeleteFails()
    {
        string eventId = Guid.NewGuid().ToString();
        EventEntity entity = new() { EventID = eventId, Name = "Taller QA" };

        _repositoryPortMock
            .Setup(x => x.GetEventByIdAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Success(entity));
        _repositoryPortMock
            .Setup(x => x.DeleteEventAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>(DomainErrors.GenericError));

        Result<Unit> result = await _handler.Handle(new AdminDeleteEventCommand(eventId), CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(DomainErrors.GenericError));
    }
}
