using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Events.Commands.AdminUpdateEvent;

public sealed record AdminUpdateEventCommand(
    string EventId,
    string EventName,
    string EventDescription,
    DateTimeOffset EventDate,
    int Duration,
    string EventTimezone) : IRequest<Result<Unit>>, IRequireAdmin;
