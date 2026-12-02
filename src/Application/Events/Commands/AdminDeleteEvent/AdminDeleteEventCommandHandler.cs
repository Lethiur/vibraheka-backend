using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.Events.Commands.AdminDeleteEvent;

public class AdminDeleteEventCommandHandler(
    IEventRepositoryPort repositoryPort,
    ILogger<AdminDeleteEventCommandHandler> logger)
    : IRequestHandler<AdminDeleteEventCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(AdminDeleteEventCommand request, CancellationToken cancellationToken)
    {
        logger.LogInformation("Deleting event {EventId}", request.EventId);

        if (!Guid.TryParse(request.EventId, out Guid parsedId) || parsedId == Guid.Empty)
        {
            return Result.Failure<Unit>(EventErrors.InvalidEventId);
        }

        Result<EventEntity> existingResult = await repositoryPort.GetEventByIdAsync(request.EventId, cancellationToken);

        if (existingResult.IsFailure)
        {
            logger.LogWarning("Event {EventId} not found: {Error}", request.EventId, existingResult.Error);
            return Result.Failure<Unit>(existingResult.Error);
        }

        Result<Unit> deleteResult = await repositoryPort.DeleteEventAsync(request.EventId, cancellationToken);

        if (deleteResult.IsFailure)
        {
            logger.LogWarning("Failed to delete event {EventId}: {Error}", request.EventId, deleteResult.Error);
            return Result.Failure<Unit>(deleteResult.Error);
        }

        logger.LogInformation("Event {EventId} successfully deleted", request.EventId);
        return Unit.Value;
    }
}
