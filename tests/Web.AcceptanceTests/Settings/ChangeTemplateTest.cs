using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces.EmailTemplates;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Web.Settings.Controllers;
using ControllerUpdateRequest = VibraHeka.Web.Settings.Controllers.UpdateTemplateForActionRequest;

namespace VibraHeka.Web.AcceptanceTests.Settings;

[TestFixture]
public class ChangeTemplateTest : GenericSettingsTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNoAuthenticationIsProvided()
    {
        // Given: no authentication headers and a valid command payload.
        RemoveAuthHeader();
        ControllerUpdateRequest command = new()
        {
            TemplateId = Guid.Empty,
            ActionType = ActionType.UserVerification
        };
        
        // When: calling change-template endpoint without auth.
        // Then: authorization middleware rejects the request.
        await PerformCallAndExpectStatusCode(
            () => InvokeUpdateAdminSettings(command),
            HttpStatusCode.Unauthorized);
    }

    [TestCase(ActionType.UserRegistered, "test/welcome-email.html")]
    [TestCase(ActionType.SubscriptionThankYou, "test/subscription-thank-you-email.html")]
    [TestCase(ActionType.TrialEndingSoon, "test/trial-ending-soon-email.html")]
    [TestCase(ActionType.PasswordChanged, "test/password-changed-email.html")]
    [TestCase(ActionType.SubscriptionCancelled, "test/password-changed-email.html")]
    [TestCase(ActionType.SubscriptionReactivated, "test/password-changed-email.html")]
    [TestCase(ActionType.ForgotPasswordCompleted, "test/password-changed-email.html")]
    [TestCase(ActionType.UserVerification, "test/user-verification-email.html")]
    [TestCase(ActionType.PasswordReset, "test/password-reset-email.html")]
    public async Task ShouldUpdateNewAdminManagedTemplatesSuccessfullyWhenUserIsAdmin(ActionType actionType, string templatePath)
    {
        // Given: a registered and authenticated admin user.
        Guid templateID = Guid.NewGuid();
        await AuthenticateAsNewAdmin();

        // And: a template entity exists in storage repository.
        await SeedEmailTemplate(templateID.ToString(), templatePath);

        // When: changing association for the requested action type.
        ControllerUpdateRequest command = new()
        {
            TemplateId = templateID,
            ActionType = actionType
        };

        // Then: endpoint should accept and persist the association.
        await PerformUpdateAdminSettings(command);
        
        bool foundAssociation = await WaitForTemplateAssociation(actionType, templateID, TimeSpan.FromSeconds(10));
        Assert.That(foundAssociation, Is.True);
    }

    [Test]
    public async Task ShouldReturnUnauthorizedWhenNonAdminAttemptsToChangeTemplate()
    {
        // Given: A registered and confirmed standard user
        await AuthenticateAsNewUser();

        // And: A command to change the template
        ControllerUpdateRequest command = new()
        {
            TemplateId = Guid.NewGuid(),
            ActionType = ActionType.UserVerification
        };

        // When: The non-admin attempts to change the template
        // Then
        await PerformCallAndExpectStatusCode(
            () => InvokeUpdateAdminSettings(command),
            HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateIdIsInvalid()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing template with invalid ID
        ControllerUpdateRequest command = new()
        {
            TemplateId = Guid.Empty,
            ActionType = ActionType.UserVerification
        };

        // Then
        await PerformCallAndExpectError(
            () => InvokeUpdateAdminSettings(command),
            EmailTemplateErrors.InvalidTempalteID);
    }

    [Test]
    public async Task ShouldReturnBadRequestWhenTemplateNotFound()
    {
        // Given: An admin user
        await AuthenticateAsNewAdmin();

        // When: Changing template to a non-existent one
        ControllerUpdateRequest command = new()
        {
            TemplateId = Guid.NewGuid(),
            ActionType = ActionType.UserVerification
        };

        // Then
        await PerformCallAndExpectError(
            () => InvokeUpdateAdminSettings(command),
            EmailTemplateErrors.TemplateNotFound);
    }

    private async Task SeedEmailTemplate(string id, string subject)
    {
        IEmailTemplatesRepository repository = GetObjectFromFactory<IEmailTemplatesRepository>();

        EmailEntity template = new()
        {
            ID = id,
            Path = subject,
            Name = "Verification Template",
            Created = DateTime.UtcNow,
            LastModified = DateTime.UtcNow
        };

        await repository.SaveTemplate(template, CancellationToken.None);
    }

    private async Task<bool> WaitForTemplateAssociation(ActionType actionType, Guid templateId, TimeSpan timeout)
    {
        DateTime deadline = DateTime.UtcNow.Add(timeout);
        while (DateTime.UtcNow < deadline)
        {
            GetTemplateResponse listResponseEntity = await PerformGetAdminSettings();
            IEnumerable<TemplateForActionDTO> associations = listResponseEntity.TemplateList;

            if (associations.Any(a => a.ActionType == actionType && a.Id == templateId))
            {
                return true;
            }

            await Task.Delay(300);
        }

        return false;
    }
}
