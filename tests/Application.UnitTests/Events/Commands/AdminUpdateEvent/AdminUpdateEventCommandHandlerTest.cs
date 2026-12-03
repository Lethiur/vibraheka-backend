using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Events.Commands.AdminUpdateEvent;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Models;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminUpdateEvent;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateEventCommandHandlerTest
{
    private Mock<IEventRepositoryPort> _eventRepositoryMock = default!;
    private Mock<IEventMeetingPort> _meetingPortMock = default!;
    private Mock<ISellableItemPort> _sellableItemPortMock = default!;
    private Mock<IProductUpdateWritePort> _productUpdatePortMock = default!;
    private Mock<ICurrentUserService> _currentUserMock = default!;
    private AdminUpdateEventCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _eventRepositoryMock = new Mock<IEventRepositoryPort>();
        _meetingPortMock = new Mock<IEventMeetingPort>();
        _sellableItemPortMock = new Mock<ISellableItemPort>();
        _productUpdatePortMock = new Mock<IProductUpdateWritePort>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(x => x.UserId).Returns("admin-user-1");

        _handler = new AdminUpdateEventCommandHandler(
            _eventRepositoryMock.Object,
            _meetingPortMock.Object,
            _sellableItemPortMock.Object,
            _productUpdatePortMock.Object,
            _currentUserMock.Object,
            Mock.Of<ILogger<AdminUpdateEventCommandHandler>>());
    }

    [Test]
    [DisplayName("Should sync Stripe and Zoom before updating DynamoDB when ExternalMeetingId is present")]
    public async Task ShouldSyncStripeAndZoomWhenExternalMeetingIdIsPresent()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(10);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = "987654321"
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _meetingPortMock
            .Setup(x => x.UpdateMeetingAsync(It.Is<UpdateEventMeetingModel>(m =>
                m.MeetingId == 987654321L &&
                m.Name == "New Event" &&
                m.Description == "New Event Description" &&
                m.StartDate == newDate &&
                m.Duration == 90 &&
                m.EventTimezone == "Europe/Madrid"), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _sellableItemPortMock
            .Setup(x => x.UpdateNameAsync("si-ev-1", "New Event", "admin-user-1", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", newDate, 90, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _meetingPortMock.VerifyAll();
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.Is<EventEntity>(e =>
            e.EventID == id &&
            e.Name == "New Event" &&
            e.Description == "New Event Description" &&
            e.EventDateUtc == newDate &&
            e.Duration == 90 &&
            e.EventTimezone == "Europe/Madrid"), CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync("si-ev-1", "New Event", "admin-user-1", CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should abort without updating DynamoDB when Zoom update fails")]
    public async Task ShouldAbortWhenZoomUpdateFails()
    {
        string id = Guid.NewGuid().ToString();
        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = "987654321"
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _meetingPortMock
            .Setup(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("Z-006"));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", DateTimeOffset.UtcNow.AddDays(5), 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.FailedToUpdateEventMeeting));
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should skip Zoom and continue with Stripe and DynamoDB when ExternalMeetingId is null")]
    public async Task ShouldSkipZoomWhenExternalMeetingIdIsNull()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(5);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = null
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _sellableItemPortMock
            .Setup(x => x.UpdateNameAsync("si-ev-1", "New Event", "admin-user-1", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", newDate, 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _meetingPortMock.Verify(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should return EV-001 when event does not exist")]
    public async Task ShouldReturnNotFoundWhenEventDoesNotExist()
    {
        string id = Guid.NewGuid().ToString();
        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Failure<EventEntity>(EventErrors.EventNotFound));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", DateTimeOffset.UtcNow.AddDays(5), 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.EventNotFound));
        _productUpdatePortMock.VerifyNoOtherCalls();
        _meetingPortMock.VerifyNoOtherCalls();
    }

    [Test]
    [DisplayName("Should abort without calling Zoom or DynamoDB when Stripe product update fails")]
    public async Task ShouldAbortWhenStripeUpdateFails()
    {
        string id = Guid.NewGuid().ToString();
        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = "987654321"
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Failure<Unit>("S-004"));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", DateTimeOffset.UtcNow.AddDays(5), 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct));
        _meetingPortMock.Verify(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should not update SellableItem name when EventName has not changed")]
    public async Task ShouldSkipSellableItemNameUpdateWhenNameUnchanged()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(5);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Same Event",
                ExternalMeetingId = "987654321"
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "Same Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _meetingPortMock
            .Setup(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "Same Event", "New Event Description", newDate, 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _meetingPortMock.Verify(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), CancellationToken.None), Times.Once);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None), Times.Once);
        _sellableItemPortMock.Verify(x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should skip Zoom and continue with Stripe and DynamoDB when ExternalMeetingId is empty")]
    public async Task ShouldSkipZoomWhenExternalMeetingIdIsEmpty()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(5);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = "   "
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _sellableItemPortMock
            .Setup(x => x.UpdateNameAsync("si-ev-1", "New Event", "admin-user-1", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", newDate, 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _meetingPortMock.Verify(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should return EV-005 without calling Zoom or DynamoDB when ExternalMeetingId is not numeric")]
    public async Task ShouldAbortWhenExternalMeetingIdIsNotNumeric()
    {
        string id = Guid.NewGuid().ToString();
        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Old Event",
                ExternalMeetingId = "invalid-meeting-id"
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "New Event", "New Event Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "New Event", "New Event Description", DateTimeOffset.UtcNow.AddDays(5), 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(EventErrors.FailedToUpdateEventMeeting));
        _meetingPortMock.Verify(x => x.UpdateMeetingAsync(It.IsAny<UpdateEventMeetingModel>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    [DisplayName("Should skip Stripe and SellableItemPort while updating Zoom and DynamoDB when Name and Description are unchanged")]
    public async Task ShouldSkipStripeAndSellableItemWhenOnlyScheduleChanged()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset newDate = DateTimeOffset.UtcNow.AddDays(12);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Same Event",
                Description = "Same Description",
                EventDateUtc = DateTimeOffset.UtcNow.AddDays(5),
                Duration = 60,
                EventTimezone = "UTC",
                ExternalMeetingId = "987654321"
            }));

        _meetingPortMock
            .Setup(x => x.UpdateMeetingAsync(It.Is<UpdateEventMeetingModel>(m =>
                m.MeetingId == 987654321L &&
                m.Name == "Same Event" &&
                m.Description == "Same Description" &&
                m.StartDate == newDate &&
                m.Duration == 90 &&
                m.EventTimezone == "Europe/Madrid"), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "  Same Event  ", "  Same Description  ", newDate, 90, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.VerifyNoOtherCalls();
        _sellableItemPortMock.VerifyNoOtherCalls();
        _meetingPortMock.VerifyAll();
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.Is<EventEntity>(e =>
            e.EventID == id &&
            e.Name == "Same Event" &&
            e.Description == "Same Description" &&
            e.EventDateUtc == newDate &&
            e.Duration == 90 &&
            e.EventTimezone == "Europe/Madrid" &&
            e.LastModifiedBy == "admin-user-1"), CancellationToken.None), Times.Once);
    }

    [Test]
    [DisplayName("Should sync Stripe but skip UpdateNameAsync when only Description changed")]
    public async Task ShouldSyncStripeAndSkipUpdateNameWhenOnlyDescriptionChanged()
    {
        string id = Guid.NewGuid().ToString();
        DateTimeOffset eventDate = DateTimeOffset.UtcNow.AddDays(5);

        _eventRepositoryMock
            .Setup(x => x.GetEventByIdAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new EventEntity
            {
                EventID = id,
                Name = "Same Event",
                Description = "Old Description",
                EventDateUtc = eventDate,
                Duration = 60,
                EventTimezone = "Europe/Madrid",
                ExternalMeetingId = null
            }));

        _sellableItemPortMock
            .Setup(x => x.GetSellableItemByReferenceAsync(id, CancellationToken.None))
            .ReturnsAsync(Result.Success(new SellableItemEntity
            {
                SellableItemID = "si-ev-1",
                ReferenceID = id,
                ExternalProductID = "prod_ev_1"
            }));

        _productUpdatePortMock
            .Setup(x => x.UpdateProductInGatewayAsync("prod_ev_1", "Same Event", "Updated Description", CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        _eventRepositoryMock
            .Setup(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        Result<Unit> result = await _handler.Handle(
            new AdminUpdateEventCommand(id, "Same Event", "Updated Description", eventDate, 60, "Europe/Madrid"),
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        _productUpdatePortMock.Verify(
            x => x.UpdateProductInGatewayAsync("prod_ev_1", "Same Event", "Updated Description", CancellationToken.None),
            Times.Once);
        _sellableItemPortMock.Verify(
            x => x.UpdateNameAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _eventRepositoryMock.Verify(x => x.UpdateEventAsync(It.IsAny<EventEntity>(), CancellationToken.None), Times.Once);
    }
}
