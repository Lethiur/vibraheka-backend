using System.Net;
using System.Text;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.EmailTemplates;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class GetTemplateContentTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenGettingContentWithoutAuthentication()
    {
        // Given: request without an authorization header.
        RemoveAuthHeader();
        // When: reading template contents endpoint.
        // Then: endpoint should reject unauthenticated request.
        await PerformCallAndExpectStatusCode(
            () => InvokeGetTemplateContent(Guid.NewGuid().ToString()),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnTemplateContentWhenTemplateHasFile()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // And: A template created WITH a file
        string templateName = $"FullTemplateContent-{TheFaker.Random.AlphaNumeric(8)}";
        await PerformCreateTemplate(new CreateEmailTemplateRequest { Name = templateName });

        GetTemplatesResponse listEntity = await PerformGetTemplate();
        SimpleEmailTemplateDTO template = listEntity.Templates
            .First(t => t.Name == templateName);

        // And: The content is sent
        using MultipartFormDataContent form = BuildChangeTemplateContentFormData(template.ID.ToString(),
            Encoding.UTF8.GetBytes("[]"), "template.json", "application/json");
        await PerformUpdateTemplateContent(template.ID.ToString(), form);
        
        // When: Getting the content
        // Then
        GetEmailTemplateContentResponse contentEntity = await PerformGetTemplateContent(template.ID.ToString());
        Assert.That(contentEntity, Is.Not.Null);
        Assert.That(contentEntity.Url, Is.Not.Null);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenOnlySkeletonExists()
    {
        // Given: An admin user and a skeleton (no file)
        await AuthenticateAsNewAdmin();

        string templateName = $"SkeletonOnly-{TheFaker.Random.AlphaNumeric(8)}";
        CreateEmailTemplateResponse createResponse =
            await PerformCreateTemplate(new CreateEmailTemplateRequest { Name = templateName });
        Guid templateId = createResponse.TemplateId;

        // When: Getting the content
        // Then: Should return BadRequest with TemplateNotFound error because S3 file doesn't exist
        await PerformCallAndExpectError(
            () => InvokeGetTemplateContent(templateId.ToString()),
            EmailTemplateErrors.TemplateNotFound);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenGettingContentAsNonAdmin()
    {
        // Given: A non-admin user
        await AuthenticateAsNewUser();

        // When: Getting template contents
        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeGetTemplateContent(Guid.NewGuid().ToString()),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateIdIsInvalid()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Getting contents with invalid ID
        // Then
        await PerformCallAndExpectError(
            () => InvokeGetTemplateContent("not-a-guid"),
            EmailTemplateErrors.InvalidTemplateId);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateNotFound()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Getting contents of a non-existent template
        // Then
        await PerformCallAndExpectError(
            () => InvokeGetTemplateContent(Guid.NewGuid().ToString()),
            EmailTemplateErrors.TemplateNotFound);
    }
}
