using System.Net;
using NUnit.Framework;
using VibraHeka.Web.EmailTemplates;
using static VibraHeka.Domain.Exceptions.EmailTemplateErrors;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class CreateTemplateSkeletonTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenCreatingSkeletonWithoutAuthentication()
    {
        // Given: no bearer token in request headers.
        RemoveAuthHeader();
        string templateName = $"Skeleton-{TheFaker.Random.AlphaNumeric(8)}";

        // When: creating template skeleton.
        // Then: endpoint should reject unauthenticated access.
        await PerformCallAndExpectStatusCode(
            () => InvokeCreateTemplate(new CreateEmailTemplateRequest { Name = templateName }),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldCreateTemplateSkeletonWhenUserIsAdmin()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        string templateName = $"Skeleton-{TheFaker.Random.AlphaNumeric(8)}";

        // When: Creating a skeleton
        CreateEmailTemplateResponse responseEntity =
            await PerformCreateTemplate(
                new CreateEmailTemplateRequest { Name = templateName });

        // Then: Should return 200 OK and the template ID
        Assert.That(responseEntity, Is.Not.Null);

        // Verify the skeleton exists in the summary list (Happy Path check)
        GetTemplatesResponse listResponseEntity = await PerformGetTemplate();
        IEnumerable<SimpleEmailTemplateDTO> templates = listResponseEntity.Templates;
        Assert.That(templates.Any(t => t.Id == responseEntity.TemplateId && t.Name == templateName), Is.True);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenCreatingSkeletonAsNonAdmin()
    {
        // Given: A non-admin user
        await AuthenticateAsNewUser();

        // When: Creating a skeleton
        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeCreateTemplate(new CreateEmailTemplateRequest { Name = "Unauthorized" }),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateNameIsTooShort()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Creating a skeleton with a name too short
        // Then
        await PerformCallAndExpectError(
            () => InvokeCreateTemplate(new CreateEmailTemplateRequest { Name = "Ab" }),
            InvalidTemplateName);
    }
}
