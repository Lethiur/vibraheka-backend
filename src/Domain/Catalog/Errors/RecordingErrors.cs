namespace VibraHeka.Domain.Catalog.Errors;

public static class RecordingErrors
{
    public const string InvalidName = "REC-006";
    public const string InvalidDescription = "REC-007";
    public const string InvalidType = "REC-008";
    public const string InvalidTier = "REC-009";
    public const string InvalidFile = "REC-010";
    public const string UploadFailed = "REC-011";
    public const string UrlGenerationFailed = "REC-012";

    // REC-NNN domain errors
    public const string NotFound = "REC-001";
    public const string InvalidRecordingId = "REC-002";
    public const string OnlyForSubscribers = "REC-003";
    public const string DeleteFailed = "REC-004";
    public const string PersistenceFailed = "REC-005";
}
