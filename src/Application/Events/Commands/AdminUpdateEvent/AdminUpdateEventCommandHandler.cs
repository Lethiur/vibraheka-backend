using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Application.Events.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Models;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.Events.Commands.AdminUpdateEvent;

public sealed class AdminUpdateEventCommandHandler(
    IEventRepositoryPort repositoryPort,
    IEventMeetingPort meetingPort,
    IEventWritePort eventWritePort,
    ISyncCatalogProductUpdateUseCase syncCatalogProductUpdateUseCase,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateEventCommandHandler> logger)
    : IRequestHandler<AdminUpdateEventCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(
        AdminUpdateEventCommand request,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Updating event {EventId}", request.EventId);

        Result<EventEntity> existingResult =
            await repositoryPort.GetEventByIdAsync(request.EventId, cancellationToken);
        if (existingResult.IsFailure)
        {
            logger.LogWarning("Event {EventId} not found: {Error}", request.EventId, existingResult.Error);
            return Result.Failure<Unit>(existingResult.Error);
        }

        EventEntity existing = existingResult.Value;
        ProductEntity currentProduct = new()
        {
            ID = existing.ID,
            Name = existing.Name,
            Description = existing.Description
        };
        string trimmedName = request.EventName.Trim();
        string trimmedDescription = request.EventDescription.Trim();
        string trimmedTimezone = request.EventTimezone.Trim();

        UpdateEventMeetingModel? previousMeeting = null;
        if (!string.IsNullOrWhiteSpace(existing.ExternalMeetingId))
        {
            if (!long.TryParse(existing.ExternalMeetingId, out long meetingId))
            {
                logger.LogError("Invalid ExternalMeetingId {ExternalMeetingId} for event {EventId}",
                    existing.ExternalMeetingId, request.EventId);
                return Result.Failure<Unit>(EventErrors.FailedToUpdateEventMeeting);
            }

            previousMeeting = new UpdateEventMeetingModel
            {
                MeetingId = meetingId,
                Name = existing.Name,
                Description = existing.Description,
                StartDate = existing.EventDateUtc,
                Duration = existing.Duration,
                EventTimezone = existing.EventTimezone
            };
            UpdateEventMeetingModel updatedMeeting = new()
            {
                MeetingId = meetingId,
                Name = trimmedName,
                Description = trimmedDescription,
                StartDate = request.EventDate,
                Duration = request.Duration,
                EventTimezone = trimmedTimezone
            };

            Result<Unit> zoomUpdateResult = await meetingPort.UpdateMeetingAsync(updatedMeeting, cancellationToken);
            if (zoomUpdateResult.IsFailure)
            {
                logger.LogError("Failed to update Zoom meeting {MeetingId} for event {EventId}: {Error}",
                    meetingId, request.EventId, zoomUpdateResult.Error);
                return Result.Failure<Unit>(EventErrors.FailedToUpdateEventMeeting);
            }
        }

        string modifiedBy = currentUserService.UserId ?? string.Empty;
        existing.Name = trimmedName;
        existing.Description = trimmedDescription;
        existing.EventDateUtc = request.EventDate;
        existing.Duration = request.Duration;
        existing.EventTimezone = trimmedTimezone;
        existing.LastModified = DateTimeOffset.UtcNow;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult;
        try
        {
            updateResult = await syncCatalogProductUpdateUseCase.UpdateAsync(
                new CatalogProductUpdateRequest
                {
                    ProductReference = new ProductReference(ProductType.Event, request.EventId),
                    CurrentProduct = currentProduct,
                    UpdatedProduct = existing,
                    ProductWriteOperation = eventWritePort.UpdateEvent(existing),
                    PersistenceFailureError = EventErrors.FailedToUpdateEvent
                },
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (previousMeeting is not null)
            {
                await RestoreMeetingAsync(previousMeeting);
            }
            throw;
        }

        if (updateResult.IsFailure)
        {
            if (previousMeeting is not null)
            {
                await RestoreMeetingAsync(previousMeeting);
            }

            logger.LogWarning("Failed to update event {EventId}: {Error}", request.EventId, updateResult.Error);
        }

        return updateResult;
    }

    private async Task RestoreMeetingAsync(UpdateEventMeetingModel previousMeeting)
    {
        Result<Unit> restoreResult = await meetingPort.UpdateMeetingAsync(previousMeeting, CancellationToken.None);
        if (restoreResult.IsFailure)
        {
            logger.LogError(
                "Failed to restore Zoom meeting {MeetingId} after catalog update failure: {Error}",
                previousMeeting.MeetingId,
                restoreResult.Error);
        }
    }
}
