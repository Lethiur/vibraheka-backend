using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Application.Events.Commands.AdminUpdateEvent;
using VibraHeka.Application.Events.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Models;
using VibraHeka.Domain.Events.Ports.Out;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminUpdateEvent;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateEventCommandHandlerTest
{
    private Mock<IEventRepositoryPort> EventRepositoryPortMock = default!;
    private Mock<IEventMeetingPort> EventMeetingPortMock = default!;
    private Mock<IEventWritePort> EventWritePortMock = default!;
    private Mock<ISyncCatalogProductUpdateUseCase> SyncCatalogProductUpdateUseCaseMock = default!;
    private Mock<ICurrentUserService> CurrentUserServiceMock = default!;
    private AdminUpdateEventCommandHandler Handler = default!;

    [SetUp]
    public void SetUp()
    {
        EventRepositoryPortMock = new Mock<IEventRepositoryPort>();
        EventMeetingPortMock = new Mock<IEventMeetingPort>();
        EventWritePortMock = new Mock<IEventWritePort>();
        SyncCatalogProductUpdateUseCaseMock = new Mock<ISyncCatalogProductUpdateUseCase>();
        CurrentUserServiceMock = new Mock<ICurrentUserService>();
        CurrentUserServiceMock.Setup(service => service.UserId).Returns("admin-user-1");

        Handler = new AdminUpdateEventCommandHandler(
            EventRepositoryPortMock.Object,
            EventMeetingPortMock.Object,
            EventWritePortMock.Object,
            SyncCatalogProductUpdateUseCaseMock.Object,
            CurrentUserServiceMock.Object,
            Mock.Of<ILogger<AdminUpdateEventCommandHandler>>());
    }

    [Test]
    [DisplayName("Should coordinate an event update as a typed catalog product")]
    public async Task ShouldCoordinateEventUpdateAsTypedCatalogProduct()
    {
        // Given: an event without a meeting and a write operation for its persisted update.
        string eventId = Guid.NewGuid().ToString();
        DateTimeOffset eventDate = DateTimeOffset.UtcNow.AddDays(10);
        EventEntity existing = new()
        {
            EventID = eventId,
            Name = "Old event",
            Description = "Old description",
            ExternalMeetingId = null
        };
        Mock<ITransactionalWriteOperation> writeOperationMock = new();
        EventRepositoryPortMock
            .Setup(port => port.GetEventByIdAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        EventWritePortMock
            .Setup(port => port.UpdateEvent(existing))
            .Returns(writeOperationMock.Object);
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        // When: the event title and schedule are updated.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateEventCommand(
                eventId, "  New event  ", "  New description  ", eventDate, 90, "Europe/Madrid"),
            CancellationToken.None);

        // Then: the event write and external product update are coordinated together.
        Assert.That(result.IsSuccess, Is.True,
            $"Expected success but got '{(result.IsSuccess ? "N/A" : result.Error)}'");
        Assert.That(existing.Name, Is.EqualTo("New event"),
            $"Expected trimmed name but got '{existing.Name}'");
        Assert.That(existing.EventDateUtc, Is.EqualTo(eventDate),
            $"Expected event date '{eventDate}' but got '{existing.EventDateUtc}'");
        EventWritePortMock.Verify(port => port.UpdateEvent(existing), Times.Once);
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.Event, eventId) &&
                request.CurrentProduct.Name == "Old event" &&
                request.CurrentProduct.Description == "Old description" &&
                request.UpdatedProduct.Name == "New event" &&
                request.UpdatedProduct.Description == "New description" &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object) &&
                request.PersistenceFailureError == EventErrors.FailedToUpdateEvent),
            CancellationToken.None),
            Times.Once);
        EventRepositoryPortMock.Verify(port => port.GetEventByIdAsync(eventId, CancellationToken.None), Times.Once);
        EventMeetingPortMock.VerifyNoOtherCalls();
        EventRepositoryPortMock.VerifyNoOtherCalls();
        EventWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should restore the Zoom meeting when coordinated event persistence fails")]
    public async Task ShouldRestoreZoomMeetingWhenCoordinatedUpdateFails()
    {
        // Given: an event with an existing Zoom meeting and failed local catalog coordination.
        string eventId = Guid.NewGuid().ToString();
        DateTimeOffset originalDate = DateTimeOffset.UtcNow.AddDays(2);
        DateTimeOffset requestedDate = DateTimeOffset.UtcNow.AddDays(10);
        EventEntity existing = new()
        {
            EventID = eventId,
            Name = "Old event",
            Description = "Old description",
            EventDateUtc = originalDate,
            Duration = 45,
            EventTimezone = "UTC",
            ExternalMeetingId = "987654321"
        };
        Mock<ITransactionalWriteOperation> writeOperationMock = new();
        EventRepositoryPortMock
            .Setup(port => port.GetEventByIdAsync(eventId, CancellationToken.None))
            .ReturnsAsync(Result.Success(existing));
        EventWritePortMock
            .Setup(port => port.UpdateEvent(existing))
            .Returns(writeOperationMock.Object);
        EventMeetingPortMock
            .SetupSequence(port => port.UpdateMeetingAsync(
                It.IsAny<UpdateEventMeetingModel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Unit.Value))
            .ReturnsAsync(Result.Success(Unit.Value));
        SyncCatalogProductUpdateUseCaseMock
            .Setup(service => service.UpdateAsync(
                It.IsAny<CatalogProductUpdateRequest>(), CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("CATALOG-WRITE-FAILED"));

        // When: Zoom is updated, but the coordinated catalog operation fails.
        Result<Unit> result = await Handler.Handle(
            new AdminUpdateEventCommand(
                eventId, "New event", "New description", requestedDate, 90, "Europe/Madrid"),
            CancellationToken.None);

        // Then: the handler restores Zoom to the original event details and returns the failure.
        Assert.That(result.IsFailure, Is.True,
            $"Expected failure but got success with value: '{(result.IsSuccess ? result.Value : "N/A")}'");
        Assert.That(result.Error, Is.EqualTo("CATALOG-WRITE-FAILED"),
            $"Expected catalog failure but got '{result.Error}'");
        EventMeetingPortMock.Verify(port => port.UpdateMeetingAsync(
            It.Is<UpdateEventMeetingModel>(meeting =>
                meeting.MeetingId == 987654321L &&
                meeting.Name == "New event" &&
                meeting.Description == "New description" &&
                meeting.StartDate == requestedDate &&
                meeting.Duration == 90 &&
                meeting.EventTimezone == "Europe/Madrid"),
            CancellationToken.None), Times.Once);
        EventMeetingPortMock.Verify(port => port.UpdateMeetingAsync(
            It.Is<UpdateEventMeetingModel>(meeting =>
                meeting.MeetingId == 987654321L &&
                meeting.Name == "Old event" &&
                meeting.Description == "Old description" &&
                meeting.StartDate == originalDate &&
                meeting.Duration == 45 &&
                meeting.EventTimezone == "UTC"),
            CancellationToken.None), Times.Once);
        SyncCatalogProductUpdateUseCaseMock.Verify(service => service.UpdateAsync(
            It.Is<CatalogProductUpdateRequest>(request =>
                request.ProductReference == new ProductReference(ProductType.Event, eventId) &&
                request.CurrentProduct.Name == "Old event" &&
                request.CurrentProduct.Description == "Old description" &&
                request.UpdatedProduct.Name == "New event" &&
                ReferenceEquals(request.ProductWriteOperation, writeOperationMock.Object)),
            CancellationToken.None), Times.Once);
        EventWritePortMock.Verify(port => port.UpdateEvent(existing), Times.Once);
        EventRepositoryPortMock.Verify(port => port.GetEventByIdAsync(eventId, CancellationToken.None), Times.Once);
        EventMeetingPortMock.VerifyNoOtherCalls();
        EventRepositoryPortMock.VerifyNoOtherCalls();
        EventWritePortMock.VerifyNoOtherCalls();
        SyncCatalogProductUpdateUseCaseMock.VerifyNoOtherCalls();
        CurrentUserServiceMock.VerifyGet(service => service.UserId, Times.Once);
        CurrentUserServiceMock.VerifyNoOtherCalls();
        writeOperationMock.VerifyNoOtherCalls();
    }
}
