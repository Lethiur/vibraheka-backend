using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Models;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;

public sealed class AdminUpdateRecordingCommandHandler(
    IRecordingRegistryPort registryPort,
    IRecordingWritePort recordingWritePort,
    ISyncCatalogProductUpdateUseCase syncCatalogProductUpdateUseCase,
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
        ProductEntity currentProduct = new()
        {
            ID = existing.ID,
            Name = existing.Name,
            Description = existing.Description
        };
        string trimmedName = request.Name.Trim();
        string trimmedDescription = request.Description.Trim();
        string modifiedBy = currentUserService.UserId ?? string.Empty;
        DateTimeOffset modifiedAt = DateTimeOffset.UtcNow;

        existing.Name = trimmedName;
        existing.Description = trimmedDescription;
        existing.RecordingType = request.Type;
        existing.Tier = request.Tier;
        existing.LastModified = modifiedAt;
        existing.LastModifiedBy = modifiedBy;

        Result<Unit> updateResult = await syncCatalogProductUpdateUseCase.UpdateAsync(
            new CatalogProductUpdateRequest
            {
                ProductReference = new ProductReference(ProductType.DigitalRecording, request.RecordingId),
                CurrentProduct = currentProduct,
                UpdatedProduct = existing,
                ProductWriteOperation = recordingWritePort.UpdateRecording(existing),
                PersistenceFailureError = RecordingErrors.PersistenceFailed
            },
            cancellationToken);
        if (updateResult.IsFailure)
        {
            logger.LogWarning("Failed to update recording {RecordingId}: {Error}", request.RecordingId, updateResult.Error);
        }

        return updateResult;
    }
}
