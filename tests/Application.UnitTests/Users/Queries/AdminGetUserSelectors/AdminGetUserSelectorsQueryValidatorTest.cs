using FluentValidation.TestHelper;
using NUnit.Framework;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;
using VibraHeka.Domain.Users.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Verifies the inclusive page-size bounds and query binding flags accepted by the administrative user-list query.
/// </summary>
[TestFixture]
[Category("Unit")]
public sealed class AdminGetUserSelectorsQueryValidatorTest : GenericAdminGetUserSelectorsQueryValidatorTest
{
    [TestCase(1)]
    [TestCase(50)]
    [TestCase(100)]
    [DisplayName("Should accept page limits from one through one hundred")]
    public void ShouldAcceptPageLimitWithinBounds(int limit)
    {
        // Given: a query requesting a supported bounded page size.
        AdminGetUserSelectorsQuery query = new(limit, null);

        // When: the query validator evaluates the requested page size.
        TestValidationResult<AdminGetUserSelectorsQuery> result = Validator.TestValidate(query);

        // Then: no validation error is produced for an inclusive supported boundary or default-sized request.
        Assert.That(result.IsValid, Is.True,
            $"Expected limit {limit} to be valid but validation returned '{string.Join(", ", result.Errors.Select(error => error.ErrorMessage))}'");
    }

    [TestCase(0)]
    [TestCase(101)]
    [DisplayName("Should reject limits outside the inclusive page bounds")]
    public void ShouldRejectPageLimitOutsideBounds(int limit)
    {
        // Given: a query requesting a nonpositive limit or more than one hundred users.
        AdminGetUserSelectorsQuery query = new(limit, null);

        // When: the query validator evaluates the requested page size.
        TestValidationResult<AdminGetUserSelectorsQuery> result = Validator.TestValidate(query);

        // Then: the query reports the stable invalid-limit domain code.
        Assert.That(result.IsValid, Is.False,
            $"Expected limit {limit} to be invalid but validation succeeded: {result.IsValid}");
        result.ShouldHaveValidationErrorFor(request => request.Limit)
            .WithErrorMessage(UserErrors.InvalidAdminUserLimit);
    }

    [Test]
    [DisplayName("Should reject queries flagged with invalid limit model binding")]
    public void ShouldRejectInvalidLimitBinding()
    {
        // Given: a query flagged because non-numeric query binding failed before applying the default limit.
        AdminGetUserSelectorsQuery query = new(50, null, HasInvalidLimit: true);

        // When: the query validator evaluates the binding flag.
        TestValidationResult<AdminGetUserSelectorsQuery> result = Validator.TestValidate(query);

        // Then: the query reports the stable invalid-limit domain code.
        result.ShouldHaveValidationErrorFor(request => request.HasInvalidLimit)
            .WithErrorMessage(UserErrors.InvalidAdminUserLimit);
    }

    [TestCase("")]
    [TestCase("   ")]
    [DisplayName("Should reject empty or whitespace continuation tokens")]
    public void ShouldRejectBlankContinuationToken(string token)
    {
        // Given: a query supplying a blank continuation token.
        AdminGetUserSelectorsQuery query = new(50, token);

        // When: the query validator evaluates the continuation token.
        TestValidationResult<AdminGetUserSelectorsQuery> result = Validator.TestValidate(query);

        // Then: the query reports the stable invalid-cursor domain code.
        result.ShouldHaveValidationErrorFor(request => request.ContinuationToken)
            .WithErrorMessage(UserErrors.InvalidContinuationToken);
    }
}
