using System.ComponentModel;
using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Events.Commands.AdminCreateEvent;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.In;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Models;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.UnitTests.Events.Commands.AdminCreateEvent;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminCreateEventCommandHandlerTest
{
    private Mock<IEventMeetingPort> _meetingPortMock = default!;
    private Mock<IEventRepositoryPort> _repositoryPortMock = default!;
    private Mock<ICurrentUserService> _currentUserMock = default!;
    private Mock<IRegisterSellableItemPort> _sellableItemPortMock = default!;
    private Mock<ILogger<AdminCreateEventCommandHandler>> _loggerMock = default!;
    private AdminCreateEventCommandHandler _handler = default!;

    [SetUp]
    public void SetUp()
    {
        _meetingPortMock = new Mock<IEventMeetingPort>();
        _repositoryPortMock = new Mock<IEventRepositoryPort>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _sellableItemPortMock = new Mock<IRegisterSellableItemPort>();
        _loggerMock = new Mock<ILogger<AdminCreateEventCommandHandler>>();

        _currentUserMock.Setup(x => x.UserId).Returns(Guid.NewGuid().ToString());

        _handler = new AdminCreateEventCommandHandler(
            _meetingPortMock.Object,
            _repositoryPortMock.Object,
            _currentUserMock.Object,
            _sellableItemPortMock.Object,
            _loggerMock.Object);
    }

    [Test]
    [DisplayName("Should generate a Zoom-compliant meeting password with maximum 10 alphanumeric characters")]
    public async Task ShouldGenerateZoomCompliantPasswordOfAtMostTenCharacters()
    {
        AdminCreateEventCommand command = new(
            EventName: "Taller QA Zoom",
            EventDescription: "Evento de prueba",
            EventDate: DateTimeOffset.UtcNow.AddDays(5),
            Duration: 60,
            EventTimezone: "Europe/Madrid",
            Price: 15m,
            CurrencyCode: CurrencyIsoCode.EUR);

        CreateEventModel? capturedModel = null;

        _meetingPortMock
            .Setup(x => x.ScheduleMeetingAsync(It.IsAny<CreateEventModel>(), CancellationToken.None))
            .Callback<CreateEventModel, CancellationToken>((m, _) => capturedModel = m)
            .ReturnsAsync(Result.Success(new CreateEventResult
            {
                EventID = 123456789,
                JoinURL = "https://zoom.us/j/123456789",
                StartUrl = "https://zoom.us/s/123456789",
                EventPassword = "test"
            }));

        _sellableItemPortMock
            .Setup(x => x.RegisterSellableItemAsync(
                It.IsAny<ProductEntity>(),
                ProductType.Event,
                It.IsAny<Money>(),
                PriceKind.OneTime,
                null,
                CancellationToken.None))
            .ReturnsAsync(Result.Success(Unit.Value));

        EventEntity? capturedEntity = null;
        _repositoryPortMock
            .Setup(x => x.SaveEventAsync(It.IsAny<EventEntity>(), CancellationToken.None))
            .Callback<EventEntity, CancellationToken>((e, _) => capturedEntity = e)
            .ReturnsAsync((EventEntity e, CancellationToken _) => Result.Success(e));

        Result<string> result = await _handler.Handle(command, CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(capturedEntity, Is.Not.Null);
        Assert.That(capturedEntity!.ExternalMeetingId, Is.EqualTo("123456789"));
        Assert.That(capturedModel, Is.Not.Null);
        Assert.That(capturedModel!.EventPassword, Is.Not.Null.And.Not.Empty);
        Assert.That(capturedModel.EventPassword.Length, Is.LessThanOrEqualTo(10));
        Assert.That(Regex.IsMatch(capturedModel.EventPassword, "^[A-Za-z0-9]{1,10}$"), Is.True);
    }
}
