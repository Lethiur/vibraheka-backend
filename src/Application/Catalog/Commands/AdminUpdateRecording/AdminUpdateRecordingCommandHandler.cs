using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;

public sealed class AdminUpdateRecordingCommandHandler(
    IRecordingRegistryPort registryPort,
    ISellableItemPort sellableItemPort,
    IProductUpdateWritePort productUpdateWritePort,
    ICurrentUserService currentUserService,
    ILogger<AdminUpdateRecordingCommandHandler> logger)
    : IRequestHandler<AdminUpdateRecordingCommand, Result<Unit>>
{
    public async Task<Result<Unit>> Handle(
        AdminUpdateRecordingCommand request,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Updating recording {RecordingId}", request.RecordingId);

        Result<RecordingEntity> existingResult =
            await registryPort.GetByIdAsync(request.RecordingId, cancellationToken);

        if (existingResult.IsFailure)
        {
            logger.LogWarning("Recording {RecordingId} not found: {Error}", request.RecordingId, existingResult.Error);
            return Result.Failure<Unit>(existingResult.Error);
        }

        RecordingEntity existing = existingResult.Value;
        string trimmedName = request.Name.Trim();
        string trimmedDescription = request.Description.Trim();

        bool nameChanged = !string.Equals(existing.Name, trimmedName, StringComparison.Ordinal);
        bool descriptionChanged = !string.Equals(existing.Description, trimmedDescription, StringComparison.Ordinal);

        Result<SellableItemEntity?> gatewaySyncResult =
            await CatalogProductSyncHelper.ResolveAndSyncGatewayProductAsync(
                sellableItemPort,
                productUpdateWritePort,
                request.RecordingId,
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

        string modifiedBy = currentUserService.UserId ?? string.Empty;

        existing.Name = trimmedName;
        existing.Description = trimmedDescription;
        existing.RecordingType = request.Type;
        existing.Tier = request.Tier;
        existing.LastModified = DateTimeOffset.UtcNow;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult = await registryPort.UpdateRecordingAsync(existing, cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update recording {RecordingId}: {Error}", request.RecordingId, updateResult.Error);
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
