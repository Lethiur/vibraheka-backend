using FluentValidation.Results;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminCreateBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminCreateBundleCommandValidatorTest
{
    private AdminCreateBundleCommandValidator Validator = default!;

    [SetUp]
    public void SetUp()
    {
        Validator = new AdminCreateBundleCommandValidator();
    }

    [Test]
    [DisplayName("Should accept a valid bundle with heterogeneous positive-quantity components")]
    public void ShouldAcceptValidBundle()
    {
        // Given: a complete bundle command.
        AdminCreateBundleCommand command = new(
            "Starter bundle",
            "Starter bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 2)]);

        // When: the validator runs.
        ValidationResult result = Validator.Validate(command);

        // Then: no validation error is returned.
        Assert.That(result.IsValid, Is.True, $"Expected valid command but got '{result.Errors}'");
    }

    [Test]
    [DisplayName("Should reject a bundle without components")]
    public void ShouldRejectBundleWithoutComponents()
    {
        // Given: a command with an empty component collection.
        AdminCreateBundleCommand command = new("Empty bundle", "Empty bundle description", 10m, CurrencyIsoCode.EUR, []);

        // When: the validator runs.
        ValidationResult result = Validator.Validate(command);

        // Then: the bundle-specific error is returned.
        Assert.That(result.IsValid, Is.False, "Expected an empty bundle to be invalid");
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidBundleComponents),
            "Expected the invalid bundle components error");
    }

    [Test]
    [DisplayName("Should reject a component with an empty reference or non-positive quantity")]
    public void ShouldRejectInvalidComponentData()
    {
        // Given: a component missing its reference and quantity.
        AdminCreateBundleCommand command = new(
            "Invalid bundle",
            "Invalid bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("", ProductType.Event, 0)]);

        // When: the validator runs.
        ValidationResult result = Validator.Validate(command);

        // Then: both component-level rules fail.
        Assert.That(result.IsValid, Is.False, "Expected invalid component data to be rejected");
        Assert.That(result.Errors.Count, Is.GreaterThanOrEqualTo(2),
            $"Expected at least two component errors but got {result.Errors.Count}");
    }

    [Test]
    [DisplayName("Should reject a negative price and the undefined currency")]
    public void ShouldRejectInvalidPriceAndCurrency()
    {
        // Given: a command with invalid monetary input and otherwise valid components.
        AdminCreateBundleCommand command = new(
            "Invalid price bundle",
            "Invalid price bundle description",
            -1m,
            CurrencyIsoCode.XXX,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);

        // When: the validator runs.
        ValidationResult result = Validator.Validate(command);

        // Then: both monetary rules report validation failures.
        Assert.That(result.IsValid, Is.False, "Expected invalid monetary input to be rejected");
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidPrice), "Expected invalid price error");
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidCurrency), "Expected invalid currency error");
    }

    [Test]
    [DisplayName("Should reject a bundle name longer than two hundred characters")]
    public void ShouldRejectNameLongerThanMaximumLength()
    {
        // Given: a complete command whose name exceeds the API contract.
        AdminCreateBundleCommand command = new(
            new string('x', 201),
            "Valid bundle description",
            1m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);

        // When: the validator runs.
        ValidationResult result = Validator.Validate(command);

        // Then: the maximum length rule rejects the command with CAT-009.
        Assert.That(result.IsValid, Is.False, "Expected an overlong bundle name to be rejected");
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName), "Expected invalid product name error");
    }

    [Test]
    [DisplayName("Should reject an empty bundle name with CAT-009")]
    public void ShouldRejectEmptyNameWithInvalidProductName()
    {
        AdminCreateBundleCommand command = new(
            "",
            "Valid bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName));
    }

    [Test]
    [DisplayName("Should reject empty, whitespace-only, too-short, or overlong bundle description with CAT-010")]
    public void ShouldRejectInvalidDescriptionWithInvalidProductDescription()
    {
        AdminCreateBundleCommand emptyDescription = new(
            "Starter bundle",
            "",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);
        AdminCreateBundleCommand whitespaceDescription = new(
            "Starter bundle",
            "   ",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);
        AdminCreateBundleCommand shortTrimmedDescription = new(
            "Starter bundle",
            "  ab  ",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);
        AdminCreateBundleCommand longDescription = new(
            "Starter bundle",
            new string('d', 2001),
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("reference-001", ProductType.Event, 1)]);

        foreach (AdminCreateBundleCommand command in new[]
        {
            emptyDescription, whitespaceDescription, shortTrimmedDescription, longDescription
        })
        {
            ValidationResult result = Validator.Validate(command);

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors.Select(error => error.ErrorMessage),
                Contains.Item(CatalogErrors.InvalidProductDescription));
        }
    }

    [Test]
    [DisplayName("Should reject Therapy, Bundle, and out-of-range ProductType values with CAT-006")]
    public void ShouldRejectUnsupportedProductTypes()
    {
        AdminCreateBundleCommand therapyCommand = new(
            "Therapy bundle",
            "Therapy bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("therapy-001", ProductType.Therapy, 1)]);

        ValidationResult therapyResult = Validator.Validate(therapyCommand);

        Assert.That(therapyResult.IsValid, Is.False);
        Assert.That(therapyResult.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));

        AdminCreateBundleCommand nestedBundleCommand = new(
            "Nested bundle",
            "Nested bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("bundle-001", ProductType.Bundle, 1)]);

        ValidationResult nestedBundleResult = Validator.Validate(nestedBundleCommand);

        Assert.That(nestedBundleResult.IsValid, Is.False);
        Assert.That(nestedBundleResult.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));

        AdminCreateBundleCommand unknownCommand = new(
            "Unknown bundle",
            "Unknown bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [new BundleComponentInput("unknown-001", (ProductType)999, 1)]);

        ValidationResult unknownResult = Validator.Validate(unknownCommand);

        Assert.That(unknownResult.IsValid, Is.False);
        Assert.That(unknownResult.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
    }

    [Test]
    [DisplayName("Should allow the same reference ID for different component product types")]
    public void ShouldAllowReferenceIdCollisionAcrossProductTypes()
    {
        AdminCreateBundleCommand command = new(
            "Typed component bundle",
            "Typed component bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [
                new BundleComponentInput("shared-reference", ProductType.DigitalRecording, 1),
                new BundleComponentInput("shared-reference", ProductType.Event, 1)
            ]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.True,
            $"Expected distinct typed product references to be valid but got '{string.Join(", ", result.Errors.Select(error => error.ErrorMessage))}'");
    }

    [Test]
    [DisplayName("Should reject duplicate components with the same ReferenceId and ProductType")]
    public void ShouldRejectDuplicateComponents()
    {
        AdminCreateBundleCommand command = new(
            "Duplicate component bundle",
            "Duplicate component bundle description",
            10m,
            CurrencyIsoCode.EUR,
            [
                new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1),
                new BundleComponentInput("recording-001", ProductType.DigitalRecording, 2)
            ]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(error => error.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidBundleComponents));
    }
}
