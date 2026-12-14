using FluentValidation.Results;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;
using VibraHeka.Domain.Catalog.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminDeleteBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminDeleteBundleCommandValidatorTest
{
    private AdminDeleteBundleCommandValidator Validator = default!;

    [SetUp]
    public void SetUp()
    {
        Validator = new AdminDeleteBundleCommandValidator();
    }

    [Test]
    [DisplayName("Should accept a valid non-empty GUID bundleId")]
    public void ShouldAcceptValidBundleId()
    {
        AdminDeleteBundleCommand command = new(Guid.NewGuid().ToString());

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    [DisplayName("Should reject empty, whitespace, non-GUID, or empty GUID bundleId with CAT-008")]
    public void ShouldRejectInvalidBundleIds()
    {
        string[] invalidIds = ["", "   ", "not-a-guid", Guid.Empty.ToString()];

        foreach (string invalidId in invalidIds)
        {
            ValidationResult result = Validator.Validate(new AdminDeleteBundleCommand(invalidId));

            Assert.That(result.IsValid, Is.False, $"Expected '{invalidId}' to be rejected");
            Assert.That(result.Errors.Select(error => error.ErrorMessage),
                Contains.Item(CatalogErrors.InvalidProductId),
                $"Expected CAT-008 for '{invalidId}'");
        }
    }
}
