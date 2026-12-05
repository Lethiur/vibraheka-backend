namespace VibraHeka.Infrastructure.Exceptions;

/// <summary>
/// Represents error codes used in the infrastructure file management process.
/// These error codes are used to classify and identify specific issues related
/// to file management within the infrastructure layer.
/// </summary>
public class InfrastructureFileManagementErrors
{
    /// <summary>
    /// Error code indicating that an invalid key was provided during
    /// operations related to file management in the infrastructure layer.
    /// Typically used when the key is null, empty, or does not meet
    /// the required specifications for a file identifier.
    /// </summary>
    public const string InvalidKey = "IFM-000";

    /// <summary>
    /// Error code indicating that an invalid expiry date or duration was provided
    /// during operations related to file management in the infrastructure layer.
    /// This is typically used when the specified expiration value is negative or otherwise invalid.
    /// </summary>
    public const string InvalidExpiryDate = "IFM-001";

    /// <summary>
    /// Error code indicating that an invalid hash value was provided during
    /// operations related to file management in the infrastructure layer.
    /// This typically occurs when the hash is null, empty, or does not meet
    /// the expected format or standards for a valid MD5 hash.
    /// </summary>
    public const string InvalidHash = "IFM-002";

    public const string InvalidStream = "IFM-003";

    public const string UploadFailed = "IFM-004";

    public const string FileNotFound = "IFM-005";
    public const string OperationFailed = "IFM-006";

}
