using System.Diagnostics.CodeAnalysis;
using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.S3;

[SuppressMessage("ReSharper", "InconsistentNaming")]
public abstract class GenericS3Repository(IAmazonS3 client, string bucketName, ILogger? logger = null)
{
    /// <summary>
    /// Client used to communicate with AWS
    /// </summary>
    private readonly IAmazonS3 Client = client;

    /// <summary>
    /// The name of the bucket to operate with
    /// </summary>
    private readonly string BucketName = bucketName;

    /// <summary>
    /// Uploads a readable stream directly to AWS S3 asynchronously without creating temporary files on disk.
    /// </summary>
    /// <param name="stream">The readable stream containing the content to upload.</param>
    /// <param name="fileName">The target file name inside the upload path.</param>
    /// <param name="uploadPath">The folder path within the S3 bucket.</param>
    /// <param name="token">The token used to cancel the task.</param>
    /// <param name="contentType">Optional MIME content type for the uploaded object.</param>
    /// <returns>The public S3 URL if uploaded successfully; otherwise a failure result.</returns>
    protected async Task<Result<string>> UploadAsync(
        Stream stream,
        string fileName,
        string uploadPath,
        CancellationToken token,
        string? contentType = null)
    {
        if (stream is null || !stream.CanRead)
        {
            logger?.LogWarning(
                "Cannot upload file {FileName} to S3 bucket {BucketName}: invalid or unreadable stream",
                fileName,
                BucketName);
            return Result.Failure<string>(InfrastructureFileManagementErrors.InvalidStream);
        }

        if (string.IsNullOrWhiteSpace(uploadPath)
            || uploadPath.Contains('\\')
            || uploadPath.Contains("..")
            || string.IsNullOrWhiteSpace(uploadPath.Trim('/')))
        {
            logger?.LogWarning(
                "Cannot upload file {FileName} to S3 bucket {BucketName}: invalid upload path {UploadPath}",
                fileName,
                BucketName,
                uploadPath);
            return Result.Failure<string>(InfrastructureFileManagementErrors.InvalidKey);
        }

        if (string.IsNullOrWhiteSpace(fileName)
            || fileName.Contains('/')
            || fileName.Contains('\\')
            || fileName.Contains(".."))
        {
            logger?.LogWarning(
                "Cannot upload to S3 bucket {BucketName}: invalid file name {FileName}",
                BucketName,
                fileName);
            return Result.Failure<string>(InfrastructureFileManagementErrors.InvalidKey);
        }

        string normalizedUploadPath = uploadPath.Trim('/');
        string objectKey = $"{normalizedUploadPath}/{fileName.Trim()}";

        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        PutObjectRequest objectRequest = new()
        {
            BucketName = BucketName,
            Key = objectKey,
            InputStream = stream,
            AutoCloseStream = false,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType
        };

        PutObjectResponse objectAsync;
        try
        {
            objectAsync = await Client.PutObjectAsync(objectRequest, token);
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<string>(HandleError(ex));
        }

        if (objectAsync.HttpStatusCode == HttpStatusCode.OK)
        {
            return Result.Success($"https://{BucketName}.s3.{Client.Config.RegionEndpoint.SystemName}.amazonaws.com/{objectKey}");
        }

        logger?.LogError(
            "Failed to upload object {ObjectKey} to S3 bucket {BucketName}. StatusCode: {StatusCode}",
            objectKey,
            BucketName,
            objectAsync.HttpStatusCode);
        return Result.Failure<string>(InfrastructureFileManagementErrors.UploadFailed);
    }


    /// <summary>
    /// Checks asynchronously if a file exists in the specified S3 bucket.
    /// </summary>
    /// <param name="fileKey">The key of the file to check for existence on S3.</param>
    /// <param name="cancellationToken">The cancellation token used to cancel the task.</param>
    /// <returns>A result indicating whether the file exists in the bucket or not.</returns>
    protected async Task<Result<bool>> FileExistsAsync(string fileKey, CancellationToken cancellationToken)
    {
        try
        {
            await Client.GetObjectMetadataAsync(new GetObjectMetadataRequest
            {
                BucketName = BucketName,
                Key = fileKey
            }, cancellationToken);

            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<bool>(HandleError(ex));
        }
    }

    /// <summary>
    /// Retrieves the contents of a file inside the bucket using its file key
    /// </summary>
    /// <param name="fileKey">The file key to retrieve</param>
    /// <param name="token">Token used to listen for task cancellation</param>
    /// <returns>contents of the file on string form</returns>
    protected async Task<Result<string>> GetFileContents(string fileKey, CancellationToken token)
    {
        try
        {
            GetObjectResponse getObjectResponse =
                await Client.GetObjectAsync(BucketName, fileKey, token);

            await using Stream responseStream = getObjectResponse.ResponseStream;
            using StreamReader reader = new(responseStream);

            string content = await reader.ReadToEndAsync(token);
            return Result.Success(content);
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<string>(HandleError(ex));
        }
    }


    /// <summary>
    /// Generates a pre-signed URL for downloading a file from an S3 bucket.
    /// </summary>
    /// <param name="key">The unique identifier of the file in the S3 bucket.</param>
    /// <param name="expiresInSeconds">The duration in seconds for which the generated URL will remain valid.</param>
    /// <returns>A result containing the pre-signed URL if successful, or an error message if the operation fails.</returns>
    protected async Task<Result<string>> GetDownloadPreSignedUrl(string key, int expiresInSeconds)
    {
        GetPreSignedUrlRequest request = new()
        {
            BucketName = BucketName,
            Key = key,
            Expires = DateTime.UtcNow.AddSeconds(expiresInSeconds),
            Verb = HttpVerb.GET,

        };

        try
        {
            return await Client.GetPreSignedURLAsync(request);
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<string>(HandleError(ex));
        }
    }

    protected async Task<Result<string>> GetUploadPreSignedUrl(string key, int expiresInSeconds)
    {
        GetPreSignedUrlRequest request = new()
        {
            BucketName = BucketName,
            Key = key,
            Expires = DateTime.UtcNow.AddSeconds(expiresInSeconds),
            Verb = HttpVerb.PUT,

        };

        try
        {
            return await Client.GetPreSignedURLAsync(request);
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<string>(HandleError(ex));
        }
    }

    /// <summary>
    /// Deletes an object from the S3 bucket by its key.
    /// </summary>
    /// <param name="key">The key of the object to delete.</param>
    /// <param name="cancellationToken">Token used to cancel the task.</param>
    /// <returns>A success result if deleted; failure with error message otherwise.</returns>
    protected async Task<Result<Unit>> DeleteObjectAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            DeleteObjectRequest request = new() { BucketName = BucketName, Key = key };
            await Client.DeleteObjectAsync(request, cancellationToken);
            return Unit.Value;
        }
        catch (AmazonS3Exception ex)
        {
            logger?.LogError(
                ex,
                "Failed to delete object {Key} from S3 bucket {BucketName}. ErrorCode: {ErrorCode}",
                key,
                BucketName,
                ex.ErrorCode);
            return Result.Failure<Unit>(HandleError(ex));
        }
    }

    private static string HandleError(AmazonS3Exception exception)
    {
        return exception.StatusCode == HttpStatusCode.NotFound
            ? InfrastructureFileManagementErrors.FileNotFound
            : InfrastructureFileManagementErrors.OperationFailed;
    }
}
