using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Commands.AdminUpdateUserSubscription;
using VibraHeka.Domain.Commerce.Enums;
using VibraHeka.Domain.Common.Enums;
using VibraHeka.Domain.Subscriptions.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Subscriptions.Commands.AdminUpdateUserSubscription;

/// <summary>
/// Covers request validation rules for optional subscription patch fields.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateUserSubscriptionCommandValidatorTest
{
    private AdminUpdateUserSubscriptionCommandValidator Validator = default!;

    [SetUp]
    public void SetUp()
    {
        Validator = new AdminUpdateUserSubscriptionCommandValidator();
    }

    [Test]
    [DisplayName("Should reject a patch with no supplied fields")]
    public void ShouldRejectEmptyPatch()
    {
        // Given: a command with a valid target and no requested changes.
        AdminUpdateUserSubscriptionCommand command = new("valid-user-123", null, null, null);

        // When: validating the empty patch.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: the command-level rule rejects the request.
        result.ShouldHaveValidationErrorFor(request => request)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [TestCase("")]
    [TestCase("   ")]
    [DisplayName("Should reject an empty or whitespace-only target UserId")]
    public void ShouldRejectEmptyOrWhitespaceUserId(string userId)
    {
        // Given: a patch with a supplied value but an invalid target identifier.
        AdminUpdateUserSubscriptionCommand command = new(
            userId,
            null,
            SubscriptionStatus.Active,
            null);

        // When: validating the target identifier.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: the invalid UserId is rejected with the command's stable validation error.
        result.ShouldHaveValidationErrorFor(request => request.UserId)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should reject a default end date")]
    public void ShouldRejectDefaultEndDate()
    {
        // Given: a patch that supplies the default date value.
        AdminUpdateUserSubscriptionCommand command = new(
            "valid-user-123",
            default(DateTimeOffset),
            null,
            null);

        // When: validating the patch.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: the invalid date is reported against EndDate.
        result.ShouldHaveValidationErrorFor(request => request.EndDate)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should reject an undefined subscription status")]
    public void ShouldRejectUndefinedSubscriptionStatus()
    {
        // Given: a patch containing an enum value that is not defined by the domain.
        AdminUpdateUserSubscriptionCommand command = new(
            "valid-user-123",
            null,
            (SubscriptionStatus)999,
            null);

        // When: validating the patch.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: the invalid subscription status is reported.
        result.ShouldHaveValidationErrorFor(request => request.SubscriptionStatus)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should reject an undefined order status")]
    public void ShouldRejectUndefinedOrderStatus()
    {
        // Given: a patch containing an undefined order status.
        AdminUpdateUserSubscriptionCommand command = new(
            "valid-user-123",
            null,
            null,
            (OrderStatus)999);

        // When: validating the patch.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: the invalid order status is reported.
        result.ShouldHaveValidationErrorFor(request => request.OrderStatus)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should accept a patch with one valid optional field")]
    public void ShouldAcceptValidPartialPatch()
    {
        // Given: a valid target and one well-formed replacement value.
        AdminUpdateUserSubscriptionCommand command = new(
            "valid-user-123",
            null,
            SubscriptionStatus.Active,
            null);

        // When: validating the partial patch.
        TestValidationResult<AdminUpdateUserSubscriptionCommand> result = Validator.TestValidate(command);

        // Then: optional fields may be omitted when at least one valid field is supplied.
        result.ShouldNotHaveAnyValidationErrors();
    }
}
