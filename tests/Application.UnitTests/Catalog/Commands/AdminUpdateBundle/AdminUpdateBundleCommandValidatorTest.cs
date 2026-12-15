using FluentValidation.Results;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminUpdateBundle;

[TestFixture]
[Category("Unit")]
public sealed class AdminUpdateBundleCommandValidatorTest
{
    private AdminUpdateBundleCommandValidator Validator = default!;

    [SetUp]
    public void SetUp()
    {
        Validator = new AdminUpdateBundleCommandValidator();
    }

    [Test]
    [DisplayName("Should accept a valid update bundle command")]
    public void ShouldAcceptValidCommand()
    {
        AdminUpdateBundleCommand command = new(
            Guid.NewGuid().ToString(),
            "Updated bundle",
            "Updated bundle description",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 2)]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    [DisplayName("Should reject empty, whitespace, non-GUID, or empty GUID bundleId with CAT-008")]
    public void ShouldRejectEmptyBundleId()
    {
        string[] invalidIds = ["", "   ", "not-a-guid", Guid.Empty.ToString()];

        foreach (string invalidId in invalidIds)
        {
            AdminUpdateBundleCommand command = new(
                invalidId,
                "Updated bundle",
                "Updated bundle description",
                [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);

            ValidationResult result = Validator.Validate(command);

            Assert.That(result.IsValid, Is.False, $"Expected '{invalidId}' to be rejected");
            Assert.That(result.Errors.Select(e => e.ErrorMessage),
                Contains.Item(CatalogErrors.InvalidProductId),
                $"Expected CAT-008 for '{invalidId}'");
        }
    }

    [Test]
    [DisplayName("Should reject empty or overlong name with CAT-009")]
    public void ShouldRejectInvalidName()
    {
        AdminUpdateBundleCommand emptyName = new(
            Guid.NewGuid().ToString(),
            "",
            "Updated bundle description",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);
        AdminUpdateBundleCommand longName = new(
            Guid.NewGuid().ToString(),
            new string('a', 201),
            "Updated bundle description",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);

        Assert.That(Validator.Validate(emptyName).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName));
        Assert.That(Validator.Validate(longName).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName));
    }

    [Test]
    [DisplayName("Should reject empty, whitespace-only, too-short, or overlong description with CAT-010")]
    public void ShouldRejectInvalidDescription()
    {
        AdminUpdateBundleCommand emptyDescription = new(
            Guid.NewGuid().ToString(),
            "Updated bundle",
            "",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);
        AdminUpdateBundleCommand whitespaceDescription = new(
            Guid.NewGuid().ToString(),
            "Updated bundle",
            "   ",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);
        AdminUpdateBundleCommand shortTrimmedDescription = new(
            Guid.NewGuid().ToString(),
            "Updated bundle",
            "  ab  ",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);
        AdminUpdateBundleCommand longDescription = new(
            Guid.NewGuid().ToString(),
            "Updated bundle",
            new string('d', 2001),
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1)]);

        foreach (AdminUpdateBundleCommand command in new[]
        {
            emptyDescription, whitespaceDescription, shortTrimmedDescription, longDescription
        })
        {
            ValidationResult result = Validator.Validate(command);

            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Errors.Select(e => e.ErrorMessage),
                Contains.Item(CatalogErrors.InvalidProductDescription));
        }
    }

    [Test]
    [DisplayName("Should reject empty components, duplicate components, and invalid quantities with CAT-021")]
    public void ShouldRejectInvalidComponents()
    {
        AdminUpdateBundleCommand empty = new(Guid.NewGuid().ToString(), "Valid", "Valid description", []);
        AdminUpdateBundleCommand duplicate = new(
            Guid.NewGuid().ToString(),
            "Valid",
            "Valid description",
            [
                new BundleComponentInput("recording-001", ProductType.DigitalRecording, 1),
                new BundleComponentInput("recording-001", ProductType.DigitalRecording, 3)
            ]);
        AdminUpdateBundleCommand nonPositiveQty = new(
            Guid.NewGuid().ToString(),
            "Valid",
            "Valid description",
            [new BundleComponentInput("recording-001", ProductType.DigitalRecording, 0)]);

        Assert.That(Validator.Validate(empty).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidBundleComponents));
        Assert.That(Validator.Validate(duplicate).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidBundleComponents));
        Assert.That(Validator.Validate(nonPositiveQty).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidBundleComponents));
    }

    [Test]
    [DisplayName("Should reject Therapy, Bundle, and out-of-range ProductType values with CAT-006")]
    public void ShouldRejectUnsupportedProductTypes()
    {
        AdminUpdateBundleCommand therapy = new(
            Guid.NewGuid().ToString(),
            "Valid",
            "Valid description",
            [new BundleComponentInput("therapy-001", ProductType.Therapy, 1)]);
        AdminUpdateBundleCommand nestedBundle = new(
            Guid.NewGuid().ToString(),
            "Valid",
            "Valid description",
            [new BundleComponentInput("bundle-001", ProductType.Bundle, 1)]);
        AdminUpdateBundleCommand outOfRange = new(
            Guid.NewGuid().ToString(),
            "Valid",
            "Valid description",
            [new BundleComponentInput("other-001", (ProductType)999, 1)]);

        Assert.That(Validator.Validate(therapy).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
        Assert.That(Validator.Validate(nestedBundle).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
        Assert.That(Validator.Validate(outOfRange).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
    }
}
