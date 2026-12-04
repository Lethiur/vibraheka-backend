using System.Net;
using System.Text;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces.EmailTemplates;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.EmailTemplates;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class AddAttachmentToEmailTemplateTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenAddAttachmentIsCalledWithoutToken()
    {
        // Given: a valid attachment request without authentication to verify unauthorized access.
        RemoveAuthHeader();
        string templateId = Guid.NewGuid().ToString();
        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: "test.png",
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: BuildPngBytes());

        // When: submitting the add-attachment request.
        await PerformCallAndExpectStatusCode(
            () => InvokeAddAttachment(templateId, "test.png", form),
            HttpStatusCode.Unauthorized);
        
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenUserIsNotAdmin()
    {
        // Given: a non-admin user to verify authorization enforcement.
        string templateId = Guid.NewGuid().ToString("N");

        await InsertTemplateInDatabase(templateId);
        await AuthenticateAsNewUser();

        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: "test.png",
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: BuildPngBytes());

        // When: submitting the add-attachment request.
        await PerformCallAndExpectStatusCode(
            () => InvokeAddAttachment(templateId, "test.png", form),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateDoesNotExist()
    {
        // Given: an admin user with a missing template id to verify template-not-found handling.
        string templateId = Guid.NewGuid().ToString("N");

        await AuthenticateAsNewAdmin();

        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: "test.png",
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: BuildPngBytes());

        // When: submitting the add-attachment request.
        // Then
        await PerformCallAndExpectError(
            () => InvokeAddAttachment(templateId, "test.png", form),
            EmailTemplateErrors.TemplateNotFound);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenAttachmentTypeIsInvalid()
    {
        // Given: a valid admin user and invalid file bytes to verify file-type validation.
        string templateId = Guid.NewGuid().ToString("N");

        await InsertTemplateInDatabase(templateId);
        await AuthenticateAsNewAdmin();

        byte[] invalidBytes = Encoding.UTF8.GetBytes("not-an-image-or-video");
        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: "test.txt",
            fileName: "test.txt",
            contentType: "text/plain",
            fileBytes: invalidBytes);

        // When: submitting the add-attachment request.
        // Then
        await PerformCallAndExpectError(
            () => InvokeAddAttachment(templateId, "test.txt", form),
            EmailTemplateErrors.InvalidAttachmentContent);
    }

    [Test]
    public async Task ShouldReturnOkWhenAttachmentIsValidImage()
    {
        // Given: a valid admin user and an image file to verify successful upload.
        await AuthenticateAsNewAdmin();
        CreateEmailTemplateResponse createEmailTemplateResponse = await PerformCreateTemplate(new CreateEmailTemplateRequest { Name = "Acceptance Template" });

        byte[] expectedBytes = BuildPngBytes();
        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: createEmailTemplateResponse.TemplateId.ToString(),
            attachmentName: "test.png",
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: expectedBytes);

        // When: submitting the add-attachment request.
        // Then
        AddAttachmentResponse attachmentResponse =
            await PerformAddAttachment(createEmailTemplateResponse.TemplateId.ToString(), "test.png", form);
        Assert.That(attachmentResponse, Is.Not.Null);
        Assert.That(attachmentResponse.Url, Is.Not.Null);

        using HttpClient downloadClient = new();
        HttpResponseMessage s3Response = await downloadClient.GetAsync(attachmentResponse.Url);
        Assert.That(s3Response.IsSuccessStatusCode, Is.True);
        Assert.That(s3Response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        byte[] downloadedBytes = await s3Response.Content.ReadAsByteArrayAsync();
        Assert.That(downloadedBytes, Is.EqualTo(expectedBytes));
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenFileIsMissing()
    {
        // Given: an authenticated admin user and a multipart form without the file part.
        await AuthenticateAsNewAdmin();
        string templateId = Guid.NewGuid().ToString("N");
        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: "test.png",
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: null);

        // When / Then
        await PerformCallAndExpectStatusCode(
            () => InvokeAddAttachment(templateId, "test.png", form),
            HttpStatusCode.BadRequest);
    }

    [TestCase("../evil.png")]
    [TestCase("dir/file.png")]
    [TestCase(@"dir\file.png")]
    public async Task ShouldReturnBadRequestWhenAttachmentNameIsInvalid(string attachmentName)
    {
        // Given: an authenticated admin user, an existing template, and a path-traversal attachment name.
        string templateId = Guid.NewGuid().ToString("N");
        await InsertTemplateInDatabase(templateId);
        await AuthenticateAsNewAdmin();

        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: templateId,
            attachmentName: attachmentName,
            fileName: "test.png",
            contentType: "image/png",
            fileBytes: BuildPngBytes());

        // When / Then
        await PerformCallAndExpectError(
            () => InvokeAddAttachment(templateId, attachmentName, form),
            EmailTemplateErrors.InvalidAttachmentName);
    }

    [Test]
    public async Task ShouldReturnOkWhenAttachmentIsValidVideo()
    {
        // Given: a valid admin user and a video file to verify successful upload.
        await AuthenticateAsNewAdmin();
        CreateEmailTemplateResponse createEmailTemplateResponse = await PerformCreateTemplate(new CreateEmailTemplateRequest { Name = "Acceptance Template" });


        using MultipartFormDataContent form = BuildAddAttachmentForm(
            templateId: createEmailTemplateResponse.TemplateId.ToString(),
            attachmentName: "test.mp4",
            fileName: "test.mp4",
            contentType: "video/mp4",
            fileBytes: BuildMp4Bytes());

        // When: submitting the add-attachment request.
        // Then
        AddAttachmentResponse attachmentResponse =
            await PerformAddAttachment(createEmailTemplateResponse.TemplateId.ToString(), "test.mp4", form);
        Assert.That(attachmentResponse.Url, Is.Not.Null);
    }

    private async Task InsertTemplateInDatabase(string templateId)
    {
        IEmailTemplatesRepository repository = GetObjectFromFactory<IEmailTemplatesRepository>();

        EmailEntity template = new()
        {
            ID = templateId,
            Name = "Acceptance Template",
            Path = "test",
            Created = DateTime.UtcNow,
            CreatedBy = "SystemTest"
        };

        await repository.SaveTemplate(template, CancellationToken.None);
    }
}
