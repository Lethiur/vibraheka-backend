using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Subscriptions.Queries.AdminGetUserSubscription;
using VibraHeka.Domain.Subscriptions.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Subscriptions.Queries.AdminGetUserSubscription;

/// <summary>
/// Covers request validation rules for administrative subscription lookup queries.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class AdminGetUserSubscriptionQueryValidatorTest
{
    private AdminGetUserSubscriptionQueryValidator Validator = default!;

    [SetUp]
    public void SetUp()
    {
        Validator = new AdminGetUserSubscriptionQueryValidator();
    }

    [TestCase("")]
    [TestCase("   ")]
    [DisplayName("Should reject an empty or whitespace-only UserId")]
    public void ShouldRejectEmptyOrWhitespaceUserId(string userId)
    {
        // Given: a lookup query with an empty or whitespace-only target user identifier.
        AdminGetUserSubscriptionQuery query = new(userId);

        // When: validating the query.
        TestValidationResult<AdminGetUserSubscriptionQuery> result = Validator.TestValidate(query);

        // Then: the invalid UserId is rejected with the stable domain validation error.
        result.ShouldHaveValidationErrorFor(request => request.UserId)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should reject a UserId exceeding two hundred characters")]
    public void ShouldRejectTooLongUserId()
    {
        // Given: a lookup query with an overlong UserId.
        AdminGetUserSubscriptionQuery query = new(new string('a', 201));

        // When: validating the query.
        TestValidationResult<AdminGetUserSubscriptionQuery> result = Validator.TestValidate(query);

        // Then: the overlong UserId is rejected with the stable domain validation error.
        result.ShouldHaveValidationErrorFor(request => request.UserId)
            .WithErrorMessage(SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should accept a valid UserId within bounds")]
    public void ShouldAcceptValidUserId()
    {
        // Given: a lookup query with a valid target user identifier.
        AdminGetUserSubscriptionQuery query = new("valid-user-123");

        // When: validating the query.
        TestValidationResult<AdminGetUserSubscriptionQuery> result = Validator.TestValidate(query);

        // Then: no validation errors are produced.
        result.ShouldNotHaveAnyValidationErrors();
    }
}
