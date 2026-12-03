using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Events.Entities;
using VibraHeka.Domain.Events.Errors;
using VibraHeka.Domain.Events.Models;
using VibraHeka.Domain.Events.Ports.Out;

namespace VibraHeka.Application.Events.Commands.AdminUpdateEvent;

public sealed class AdminUpdateEventCommandHandler(
    IEventRepositoryPort repositoryPort,
    IEventMeetingPort meetingPort,
    ISellableItemPort sellableItemPort,
    IProductUpdateWritePort productUpdateWritePort,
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
        string trimmedName = request.EventName.Trim();
        string trimmedDescription = request.EventDescription.Trim();
        string trimmedTimezone = request.EventTimezone.Trim();

        bool nameChanged = !string.Equals(existing.Name, trimmedName, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(existing.Description, trimmedDescription, StringComparison.Ordinal);

        Result<SellableItemEntity?> gatewaySyncResult =
            await CatalogProductSyncHelper.ResolveAndSyncGatewayProductAsync(
                sellableItemPort,
                productUpdateWritePort,
                request.EventId,
                nameChanged,
                descriptionChanged,
                trimmedName,
                trimmedDescription,
                logger,
                cancellationToken);

        if (gatewaySyncResult.IsFailure)
        {
            return Result.Failure<Unit>(gatewaySyncResult.Error);
        }

        if (!string.IsNullOrWhiteSpace(existing.ExternalMeetingId))
        {
            if (!long.TryParse(existing.ExternalMeetingId, out long meetingId))
            {
                logger.LogError("Invalid ExternalMeetingId {ExternalMeetingId} for event {EventId}",
                    existing.ExternalMeetingId, request.EventId);
                return Result.Failure<Unit>(EventErrors.FailedToUpdateEventMeeting);
            }

            UpdateEventMeetingModel meetingModel = new()
            {
                MeetingId = meetingId,
                Name = trimmedName,
                Description = trimmedDescription,
                StartDate = request.EventDate,
                Duration = request.Duration,
                EventTimezone = trimmedTimezone
            };

            Result<Unit> zoomUpdateResult = await meetingPort.UpdateMeetingAsync(meetingModel, cancellationToken);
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

        Result<Unit> updateResult = await repositoryPort.UpdateEventAsync(existing, cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update event {EventId}: {Error}", request.EventId, updateResult.Error);
            return Result.Failure<Unit>(updateResult.Error);
        }

        return await CatalogProductSyncHelper.SyncSellableItemNameAsync(
            sellableItemPort,
            gatewaySyncResult.Value,
            nameChanged,
            trimmedName,
            modifiedBy,
            logger,
            cancellationToken);
    }
}
