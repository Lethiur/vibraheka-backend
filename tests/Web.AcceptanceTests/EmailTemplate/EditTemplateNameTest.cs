using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.EmailTemplates;

namespace VibraHeka.Web.AcceptanceTests.EmailTemplate;

[TestFixture]
public class EditTemplateNameTest : GenericEmailTemplatesTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenEditingNameWithoutAuthentication()
    {
        // Given: no authenticated admin context.
        RemoveAuthHeader();
        UpdateEmailTemplateNameRequest editRequest = new()
        {
            TemplateID = Guid.NewGuid(),
            Name = "NoAuthName"
        };

        // When: calling change-name endpoint.
        // Then: endpoint returns unauthorized.
        await PerformCallAndExpectStatusCode(
            () => InvokeChangeTemplateName(editRequest),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldEditTemplateNameWhenUserIsAdmin()
    {
        // Given: An admin user and an existing template skeleton
        await AuthenticateAsNewAdmin();

        string initialName = $"Initial-{TheFaker.Random.AlphaNumeric(8)}";
        CreateEmailTemplateResponse createEntity = await PerformCreateTemplate(
            new CreateEmailTemplateRequest { Name = initialName });
        Guid templateId = createEntity.TemplateId;

        // When: Changing the name
        string newName = $"Updated-{TheFaker.Random.AlphaNumeric(8)}";
        UpdateEmailTemplateNameRequest editRequest = new()
        {
            TemplateID = templateId,
            Name = newName
        };

        // Then
        await PerformChangeTemplateName(editRequest);

        // Happy Path check: Verify name updated in the list
        GetTemplatesResponse listResponseEntity = await PerformGetTemplate();
        IEnumerable<SimpleEmailTemplateDTO> templates = listResponseEntity.Templates;
        Assert.That(templates.Any(t => t.ID == templateId && t.Name == newName), Is.True);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenEditingNameAsNonAdmin()
    {
        // Given: A non-admin user
        await AuthenticateAsNewUser();

        // When: Changing a template name
        UpdateEmailTemplateNameRequest editRequest = new()
        {
            TemplateID = Guid.NewGuid(),
            Name = "Unauthorized"
        };

        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeChangeTemplateName(editRequest),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateIdIsInvalid()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing name with invalid ID
        UpdateEmailTemplateNameRequest editRequest = new UpdateEmailTemplateNameRequest()
        {
            TemplateID = Guid.Empty, 
            Name = "Valid Name"
        };

        // Then
        await PerformCallAndExpectError(
            () => InvokeChangeTemplateNameRaw(editRequest),
            EmailTemplateErrors.InvalidTempalteID);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenNewNameIsTooShort()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing name to a very short name
        UpdateEmailTemplateNameRequest editRequest = new()
        {
            TemplateID = Guid.NewGuid(),
            Name = "Ab"
        };

        // Then
        await PerformCallAndExpectError(
            () => InvokeChangeTemplateName(editRequest),
            EmailTemplateErrors.InvalidTemplateName);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateNotFound()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing name of a non-existent template
        UpdateEmailTemplateNameRequest editRequest = new()
        {
            TemplateID = Guid.NewGuid(),
            Name = "Valid Name"
        };

        // Then
        await PerformCallAndExpectError(
            () => InvokeChangeTemplateName(editRequest),
            EmailTemplateErrors.TemplateNotFound);
    }
}
