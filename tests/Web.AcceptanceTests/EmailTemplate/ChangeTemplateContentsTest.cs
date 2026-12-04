using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.EmailTemplates;
using static System.Text.Encoding;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class ChangeTemplateContentsTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenChangingContentsWithoutAuthentication()
    {
        // Given: a valid request payload but no authentication token.
        RemoveAuthHeader();
        string templateId = Guid.NewGuid().ToString();
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(templateId,
            UTF8.GetBytes("content"));

        // When: calling the change-contents endpoint.
        // Then: endpoint should reject unauthenticated access.
        await PerformCallAndExpectStatusCode(
            () => InvokeUpdateTemplateContent(templateId, form),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldChangeTemplateContentsWhenUserIsAdmin()
    {
        // Given: An admin user and an existing template skeleton
        await AuthenticateAsNewAdmin();

        CreateEmailTemplateRequest request = new()
        {
            Name = $"ContentTest-{TheFaker.Random.AlphaNumeric(8)}"
        };
        CreateEmailTemplateResponse createEntity = await PerformCreateTemplate(request);
        Guid templateId = createEntity.TemplateId;

        // And: A new content file
        string newContent = "<html><body>Updated Content</body></html>";
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(templateId.ToString(),
            UTF8.GetBytes(newContent));

        // When: Changing template contents
        // Then
        await PerformUpdateTemplateContent(templateId.ToString(), form);

        // Happy Path check: Verify the download URL can be retrieved and streams exact content with application/json Content-Type.
        GetEmailTemplateContentResponse contentResponseBody = await PerformGetTemplateContent(templateId.ToString());
        Assert.That(contentResponseBody, Is.Not.Null);
        Assert.That(contentResponseBody.Url, Is.Not.Null);

        using HttpClient downloadClient = new();
        HttpResponseMessage s3Response = await downloadClient.GetAsync(contentResponseBody.Url);
        Assert.That(s3Response.IsSuccessStatusCode, Is.True);
        Assert.That(s3Response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
        string downloadedContent = await s3Response.Content.ReadAsStringAsync();
        Assert.That(downloadedContent, Is.EqualTo(newContent));
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenChangingContentsAsNonAdmin()
    {
        // Given: A non-admin user
        await AuthenticateAsNewUser();

        // When: Changing template contents
        string templateId = Guid.NewGuid().ToString();
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(templateId,
            UTF8.GetBytes("[]"), "template.json", "application/json");

        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeUpdateTemplateContent(templateId, form),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateIdIsInvalid()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing contents with invalid ID
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData("not-a-guid",
            UTF8.GetBytes("test"), "t.txt", "text/plain");

        // Then
        await PerformCallAndExpectError(
            () => InvokeUpdateTemplateContent("not-a-guid", form),
            EmailTemplateErrors.InvalidTempalteID);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenFileIsMissing()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing contents without file
        string templateId = Guid.NewGuid().ToString();
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(templateId);

        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeUpdateTemplateContent(templateId, form),
            HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateNotFound()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing contents of a non-existent template
        string templateId = Guid.NewGuid().ToString();
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(templateId,
            UTF8.GetBytes("content"), "t.json", "application/json");

        // Then: The handler should return TemplateNotFound
        await PerformCallAndExpectError(
            () => InvokeUpdateTemplateContent(templateId, form),
            EmailTemplateErrors.TemplateNotFound);
    }
}
