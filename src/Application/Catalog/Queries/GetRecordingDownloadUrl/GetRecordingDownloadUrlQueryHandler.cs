using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using SubscriptionEntity = VibraHeka.Domain.Entities.SubscriptionEntity;

namespace VibraHeka.Application.Catalog.Queries.GetRecordingDownloadUrl;

public sealed partial class GetRecordingDownloadUrlQueryHandler(
    IRecordingRegistryPort RegistryPort,
    ICurrentUserService CurrentUserService,
    ISubscriptionService SubscriptionService,
    IRecordingStoragePort StoragePort,
    ILogger<GetRecordingDownloadUrlQueryHandler> Logger)
    : IRequestHandler<GetRecordingDownloadUrlQuery, Result<string>>
{
    public async Task<Result<string>> Handle(
        GetRecordingDownloadUrlQuery request,
        CancellationToken cancellationToken)
    {
        LogResolvingDownloadUrlForRecordingRecordingId(request.RecordingId);

        if (request.RecordingId == Guid.Empty.ToString())
        {
            LogFailedToResolveDownloadUrlForRecordingRecordingIdError(request.RecordingId, RecordingErrors.InvalidRecordingId);
            return Result.Failure<string>(RecordingErrors.InvalidRecordingId);
        }
        Result<RecordingEntity> recordingRecordResult = await RegistryPort.GetByIdAsync(request.RecordingId, cancellationToken);

        if (recordingRecordResult.IsSuccess && recordingRecordResult.Value.IsForSubscribers())
        {
            Result<SubscriptionEntity> subscriptionForUser = await SubscriptionService.GetSubscriptionForUser(CurrentUserService.UserId!, cancellationToken);

            if (subscriptionForUser.IsFailure)
            {
                LogFailedToResolveDownloadUrlForRecordingRecordingIdError(request.RecordingId, subscriptionForUser.Error);
                return Result.Failure<string>(subscriptionForUser.Error);
            }

            if (!subscriptionForUser.Value.IsActive())
            {
                LogFailedToResolveDownloadUrlForRecordingRecordingIdError(request.RecordingId, RecordingErrors.OnlyForSubscribers);
                return Result.Failure<string>(RecordingErrors.OnlyForSubscribers);
            }
        }

        return await recordingRecordResult
            .Bind(recording => StoragePort.GetDownloadUrlAsync(recording.RecordingID, cancellationToken))
            .Tap(_ => LogDownloadUrlResolvedForRecordingRecordingId(request.RecordingId))
            .TapError(error => LogFailedToResolveDownloadUrlForRecordingRecordingIdError(request.RecordingId, error));
    }

    [LoggerMessage(LogLevel.Information, "Resolving download URL for recording {RecordingId}")]
    partial void LogResolvingDownloadUrlForRecordingRecordingId(string recordingId);

    [LoggerMessage(LogLevel.Warning, "Failed to resolve download URL for recording {RecordingId}: {Error}")]
    partial void LogFailedToResolveDownloadUrlForRecordingRecordingIdError(string recordingId, string error);

    [LoggerMessage(LogLevel.Information, "Download URL resolved for recording {RecordingId}")]
    partial void LogDownloadUrlResolvedForRecordingRecordingId(string recordingId);
}



