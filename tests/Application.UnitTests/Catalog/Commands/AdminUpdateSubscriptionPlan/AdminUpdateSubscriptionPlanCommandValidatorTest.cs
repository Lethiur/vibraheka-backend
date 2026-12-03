using System.ComponentModel;
using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateSubscriptionPlan;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminUpdateSubscriptionPlanCommandValidatorTest
{
    private AdminUpdateSubscriptionPlanCommandValidator _validator = default!;

    [SetUp]
    public void SetUp() => _validator = new AdminUpdateSubscriptionPlanCommandValidator();

    [Test]
    [DisplayName("Should pass validation for valid command")]
    public void ShouldPassForValidCommand()
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.NewGuid().ToString(),
            "Plan Premium",
            "Full access plan",
            true);

        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }

    [Test]
    [DisplayName("Should fail when SubscriptionPlanId is empty GUID")]
    public void ShouldFailWhenPlanIdIsEmptyGuid()
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.Empty.ToString(),
            "Plan Premium",
            "Full access plan",
            true);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.SubscriptionPlanId)
            .WithErrorMessage(CatalogErrors.InvalidProductId);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when Name is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenNameIsInvalid(string name)
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.NewGuid().ToString(),
            name,
            "Full access plan",
            true);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage(CatalogErrors.InvalidProductName);
    }

    [Test]
    [DisplayName("Should fail when Name exceeds 200 chars")]
    public void ShouldFailWhenNameIsTooLong()
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.NewGuid().ToString(),
            new string('a', 201),
            "Full access plan",
            true);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage(CatalogErrors.InvalidProductName);
    }

    [TestCase("")]
    [TestCase("ab")]
    [TestCase("   ")]
    [DisplayName("Should fail when Description is empty, whitespace-only, or shorter than 3 trimmed chars")]
    public void ShouldFailWhenDescriptionIsInvalid(string description)
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.NewGuid().ToString(),
            "Plan Premium",
            description,
            true);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage(CatalogErrors.InvalidProductDescription);
    }

    [Test]
    [DisplayName("Should fail when Description exceeds 2000 chars")]
    public void ShouldFailWhenDescriptionIsTooLong()
    {
        AdminUpdateSubscriptionPlanCommand command = new(
            Guid.NewGuid().ToString(),
            "Plan Premium",
            new string('a', 2001),
            true);

        _validator.TestValidate(command)
            .ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage(CatalogErrors.InvalidProductDescription);
    }
}
