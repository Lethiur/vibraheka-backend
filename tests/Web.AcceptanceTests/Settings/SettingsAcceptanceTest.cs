using System.ComponentModel;
using CSharpFunctionalExtensions;
using MediatR;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces.EmailTemplates;
using VibraHeka.Domain.Entities;
using VibraHeka.Web.Settings.Controllers;
using ControllerUpdateRequest = VibraHeka.Web.Settings.Controllers.UpdateTemplateForActionRequest;

namespace VibraHeka.Web.AcceptanceTests.Settings;

[TestFixture]
[System.ComponentModel.Description("Settings acceptance tests")]
public class SettingsAcceptanceTest : GenericSettingsTest
{
    [Test]
    [DisplayName("Should update verification email template successfully when user is admin")]
    public async Task ShouldUpdateVerificationEmailTemplateSuccessfullyWhenUserIsAdmin()
    {
        // Given: A registered and confirmed admin user
        Guid templateID = Guid.NewGuid();
        await AuthenticateAsNewAdmin();

        // And: Template in the DB
        await SeedEmailTemplate(templateID.ToString(), "test/verification-email.html");

        // And: A command to change the template
        ControllerUpdateRequest command = new()
        {
            TemplateId = templateID,
            ActionType = VibraHeka.Web.Settings.Controllers.ActionType.UserVerification
        };

        // When: The admin attempts to change the template
        // Then: The response should be 200 OK
        await PerformUpdateAdminSettings(command);
    }

    [Test]
    [DisplayName("Should return all templates for actions when user is admin")]
    public async Task ShouldReturnAllTemplatesForActionsWhenUserIsAdmin()
    {
        // Given: An authenticated admin
        await AuthenticateAsNewAdmin();

        // When: Requesting all templates for actions
        // Then: Should return 200 OK
        GetTemplateResponse performGetAdminSettings = await PerformGetAdminSettings();
        Assert.That(performGetAdminSettings, Is.Not.Null);
    }

    private async Task SeedEmailTemplate(string id, string subject)
    {
        IEmailTemplatesRepository repository = GetObjectFromFactory<IEmailTemplatesRepository>();

        EmailEntity template = new()
        {
            ID = id,
            Path = subject,
            Created = DateTime.UtcNow,
            LastModified = DateTime.UtcNow
        };

        Result<Unit> saveTemplate = await repository.SaveTemplate(template, CancellationToken.None);
        Assert.That(saveTemplate.IsSuccess, Is.True);
    }
}
