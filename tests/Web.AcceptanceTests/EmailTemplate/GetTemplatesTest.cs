using System.Net;
using NUnit.Framework;
using VibraHeka.Web.EmailTemplates;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class GetTemplatesTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnOkAndTemplatesWhenUserIsAdmin()
    {
        // Given: an admin user to verify access and successful response.
        await AuthenticateAsNewAdmin();

        // When: requesting all templates.
        GetTemplatesResponse response = await PerformGetTemplate();
        foreach (SimpleEmailTemplateDTO template in response.Templates)
        {
            Assert.That(template.Id, Is.Not.EqualTo(Guid.Empty));
        }
    }

    [Test]
    public async Task ShouldReflectNewlyCreatedTemplateInList()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // And: A newly created template
        CreateEmailTemplateRequest createEmailTemplateRequest = new() { Name = $"NewListTemplate-{TheFaker.Random.AlphaNumeric(8)}" };

        // When: requesting all templates.
        await PerformCreateTemplate(createEmailTemplateRequest);
        
        // Then: The list should contain the new template
        GetTemplatesResponse responseEntity = await PerformGetTemplate();
        IEnumerable<SimpleEmailTemplateDTO> templates = responseEntity.Templates;

        Assert.That(templates, Is.Not.Null);
        Assert.That(templates.Any(t => t.Name == createEmailTemplateRequest.Name), Is.True);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenUserIsNotAdmin()
    {
        // Given: a non-admin user to verify authorization is enforced.
        await AuthenticateAsNewUser();

        // When: requesting all templates.
        await PerformCallAndExpectStatusCode(
            InvokeGetTemplate,
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenRequestIsUnauthenticated()
    {
        // Given: no authentication header to verify unauthenticated access is rejected.
        RemoveAuthHeader();

        // When: requesting all templates.
        await PerformCallAndExpectStatusCode(
            InvokeGetTemplate,
            HttpStatusCode.Unauthorized);
    }
}
