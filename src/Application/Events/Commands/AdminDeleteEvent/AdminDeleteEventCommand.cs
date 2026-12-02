using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Events.Commands.AdminDeleteEvent;

public record AdminDeleteEventCommand(string EventId) : IRequest<Result<Unit>>, IRequireAdmin;
