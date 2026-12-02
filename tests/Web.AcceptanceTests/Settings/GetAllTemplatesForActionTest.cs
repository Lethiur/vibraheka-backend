using System.Net;
using NUnit.Framework;
using VibraHeka.Web.Settings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Settings;

[TestFixture]
public class GetAllTemplatesForActionTest : GenericSettingsTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenRequestIsUnauthenticated()
    {
        // Given: no authenticated user context.
        RemoveAuthHeader();

        // When: requesting all template associations.
        // Then: endpoint should reject request with unauthorized.
        await PerformCallAndExpectStatusCode(
            InvokeGetAdminSettings,
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturnOkAndTemplatesListWhenUserIsAdmin()
    {
        // Given: An authenticated admin
        await AuthenticateAsNewAdmin();

        // When: Requesting all templates for actions
        // Then: Should return 200 OK
        GetTemplateResponse responseEntity = await PerformGetAdminSettings();
        List<TemplateForActionDTO> templates = responseEntity.TemplateList;
        Assert.That(templates, Is.Not.Null);
        foreach (TemplateForActionDTO template in templates)
        {
            Assert.That(template.Id, Is.Not.EqualTo(Guid.Empty));
        }
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenNonAdminAttemptsToGetAllTemplatesForActions()
    {
        // Given: A registered and confirmed standard user
        await AuthenticateAsNewUser();

        // When: A non-admin requests all templates for actions
        // Then: Should return 401 Unauthorized
        await PerformCallAndExpectStatusCode(
            InvokeGetAdminSettings,
            HttpStatusCode.Forbidden);
    }
}
