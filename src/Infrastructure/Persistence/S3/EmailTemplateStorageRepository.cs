using Amazon.S3;
using CSharpFunctionalExtensions;
using MediatR;
using Microsoft.Extensions.Logging;
using VibraHeka.Domain.Common.Interfaces.EmailTemplates;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Infrastructure.Entities;
using VibraHeka.Infrastructure.Exceptions;

namespace VibraHeka.Infrastructure.Persistence.S3;

/// <summary>
/// A repository for managing email templates stored in an S3 bucket. This repository
/// provides methods to retrieve, save, delete, and authorize access to email templates.
/// </summary>
/// <remarks>
/// This class extends the <c>GenericS3Repository</c> to provide S3-specific functionality
/// for email template operations and implements the <c>IEmailTemplateStorageRepository</c>
/// interface.
/// </remarks>
public class EmailTemplateStorageRepository(
    IAmazonS3 client,
    AWSConfig options,
    ILogger<EmailTemplateStorageRepository>? logger = null)
    : GenericS3Repository(client, options.EmailTemplatesBucketName, logger), IEmailTemplateStorageRepository
{


    /// <summary>
    /// Retrieves the email template identified by the specified template ID.
    /// </summary>
    /// <param name="templateID">The unique identifier of the email template to retrieve.</param>
    /// <returns>A result containing a stream of the template content if successful; otherwise, an error result.</returns>
    /// <exception cref="NotImplementedException">Thrown when this method is not implemented.</exception>
    public Task<Result<string>> GetTemplateUrlAsync(string templateID)
    {
        return GetDownloadPreSignedUrl($"{templateID}/template.json", 60)
            .MapError(error => error switch
            {
                InfrastructureFileManagementErrors.FileNotFound => EmailTemplateErrors.TemplateNotFound,
                InfrastructureFileManagementErrors.InvalidKey => EmailTemplateErrors.InvalidTemplateId,
                _ => EmailTemplateErrors.StorageOperationFailed
            });
    }

    /// <summary>
    /// Saves the provided email template to the storage repository identified by the specified template ID.
    /// </summary>
    /// <param name="templateID">The unique identifier for the email template to save.</param>
    /// <param name="templateStream">The stream containing the content of the email template to be saved.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the save operation.</param>
    /// <returns>A result indicating success or failure of the save operation.</returns>
    public Task<Result<string>> SaveTemplate(string templateID, Stream templateStream,
        CancellationToken cancellationToken)
    {
        return UploadAsync(templateStream, "template.json", templateID, cancellationToken, "application/json")
            .MapError(error => error switch
            {
                InfrastructureFileManagementErrors.InvalidKey => EmailTemplateErrors.InvalidTemplateId,
                InfrastructureFileManagementErrors.InvalidStream => EmailTemplateErrors.InvalidTemplateContent,
                _ => EmailTemplateErrors.StorageOperationFailed
            });
    }

    /// <summary>
    /// Checks if an email template exists in the storage for the specified template ID.
    /// </summary>
    /// <param name="templateID">The unique identifier of the email template to check for existence.</param>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    /// <returns>A result containing a boolean value indicating whether the template exists.</returns>
    /// <exception cref="NotImplementedException">Thrown when this method is not implemented.</exception>
    public Task<Result<bool>> TemplateExistsAsync(string templateID, CancellationToken cancellationToken)
    {
        return FileExistsAsync($"{templateID}/template.json", cancellationToken)
            .MapError(error => error == InfrastructureFileManagementErrors.InvalidKey
                ? EmailTemplateErrors.InvalidTemplateId
                : EmailTemplateErrors.StorageOperationFailed);
    }

    /// <summary>
    /// Saves an attachment associated with the specified email template ID into the storage repository.
    /// </summary>
    /// <param name="templateID">The unique identifier of the email template to which the attachment belongs.</param>
    /// <param name="attachmentStream">The stream representing the attachment content to be saved.</param>
    /// <param name="attachmentName">The name of the attachment to be saved.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>A result containing the path of the saved attachment if successful; otherwise, an error result.</returns>
    public Task<Result<string>> SaveAttachment(string templateID, Stream attachmentStream, string attachmentName,
        CancellationToken cancellationToken)
    {
        string contentType = ResolveAttachmentContentType(attachmentName);
        return UploadAsync(attachmentStream, attachmentName, $"{templateID}/attachments", cancellationToken, contentType)
            .MapError(error => error switch
            {
                InfrastructureFileManagementErrors.InvalidKey => EmailTemplateErrors.InvalidAttachmentName,
                InfrastructureFileManagementErrors.InvalidStream => EmailTemplateErrors.InvalidAttachmentContent,
                _ => EmailTemplateErrors.StorageOperationFailed
            });
    }

    private static string ResolveAttachmentContentType(string attachmentName)
    {
        string extension = string.IsNullOrWhiteSpace(attachmentName)
            ? string.Empty
            : Path.GetExtension(attachmentName).Trim().ToLowerInvariant();

        return extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".mp4" => "video/mp4",
            ".mov" => "video/quicktime",
            ".avi" => "video/x-msvideo",
            ".mkv" => "video/x-matroska",
            ".ogg" => "video/ogg",
            _ => "application/octet-stream"
        };
    }

    /// <summary>
    /// Deletes the email template identified by the specified template ID from the storage repository.
    /// </summary>
    /// <param name="templateID">The unique identifier of the email template to delete.</param>
    /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
    /// <returns>A result indicating success if the template was deleted; otherwise, an error result.</returns>
    /// <exception cref="NotImplementedException">Thrown when this method is not implemented.</exception>
    public Task<Result<Unit>> DeleteTemplate(string templateID, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
