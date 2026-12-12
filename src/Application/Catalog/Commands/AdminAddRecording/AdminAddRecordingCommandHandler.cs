using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using NMoneys;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminAddRecording;

public sealed class AdminAddRecordingCommandHandler(
    IRecordingStoragePort StoragePort,
    IRecordingWritePort RecordingWritePort,
    ISellableItemRegistrationService RegistrationService,
    ICurrentUserService CurrentUserService,
    ILogger<AdminAddRecordingCommandHandler> Logger)
    : IRequestHandler<AdminAddRecordingCommand, Result<AddRecordingResult>>
{
    public async Task<Result<AddRecordingResult>> Handle(
        AdminAddRecordingCommand request,
        CancellationToken cancellationToken)
    {
        string recordingId = Guid.NewGuid().ToString();

        RecordingEntity entity = new()
        {
            RecordingID = recordingId,
            Name = request.Name,
            Description = request.Description,
            Tier = request.Tier,
            IsActive = true,
            RecordingType = request.Type,
            Created = DateTimeOffset.UtcNow,
            CreatedBy = CurrentUserService.UserId,
            LastModified = DateTimeOffset.UtcNow,
            LastModifiedBy = CurrentUserService.UserId
        };

        SellableItemRegistrationRequest registrationRequest = new()
        {
            GatewayProduct = entity,
            ReferenceId = recordingId,
            Name = entity.Name,
            Type = SellableItemType.Product,
            ProductType = ProductType.DigitalRecording,
            Price = new Money(request.Price, request.CurrencyCode),
            Kind = PriceKind.OneTime,
            AdditionalWriteOperations = [RecordingWritePort.CreateRecording(entity)]
        };
        Result<Unit> productRegistrationResult =
            await RegistrationService.RegisterAsync(registrationRequest, cancellationToken);

        if (productRegistrationResult.IsFailure)
        {
            Logger.LogWarning("Failed to register recording {RecordingId}: {Error}", recordingId,
                productRegistrationResult.Error);
            return Result.Failure<AddRecordingResult>(productRegistrationResult.Error);
        }

        Logger.LogInformation(
            "Recording {RecordingId} persisted. Generating pre-signed upload URL for",
            recordingId);

        Result<string> urlResult = await StoragePort.GetUploadUrlAsync(entity.RecordingID, cancellationToken);
        if (urlResult.IsFailure)
        {
            Logger.LogWarning("Failed to generate upload URL for recording {RecordingId}: {Error}", recordingId,
                urlResult.Error);
            return Result.Failure<AddRecordingResult>(urlResult.Error);
        }

        Logger.LogInformation("Recording {RecordingId} ready for direct upload", entity.RecordingID);
        return Result.Success(new AddRecordingResult(entity.RecordingID, urlResult.Value));
    }
}
