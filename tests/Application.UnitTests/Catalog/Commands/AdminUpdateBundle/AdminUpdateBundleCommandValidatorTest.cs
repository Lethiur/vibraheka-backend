using FluentValidation.Results;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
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
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 2)]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    [DisplayName("Should reject empty bundleId with CAT-008")]
    public void ShouldRejectEmptyBundleId()
    {
        AdminUpdateBundleCommand command = new(
            "",
            "Updated bundle",
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 1)]);

        ValidationResult result = Validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidProductId));
    }

    [Test]
    [DisplayName("Should reject empty or overlong name with CAT-009")]
    public void ShouldRejectInvalidName()
    {
        AdminUpdateBundleCommand emptyName = new(
            Guid.NewGuid().ToString(),
            "",
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 1)]);
        AdminUpdateBundleCommand longName = new(
            Guid.NewGuid().ToString(),
            new string('a', 201),
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 1)]);

        Assert.That(Validator.Validate(emptyName).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName));
        Assert.That(Validator.Validate(longName).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductName));
    }

    [Test]
    [DisplayName("Should reject empty components, duplicate components, and invalid quantities with CAT-021")]
    public void ShouldRejectInvalidComponents()
    {
        AdminUpdateBundleCommand empty = new(Guid.NewGuid().ToString(), "Valid", []);
        AdminUpdateBundleCommand duplicate = new(
            Guid.NewGuid().ToString(),
            "Valid",
            [
                new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 1),
                new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 3)
            ]);
        AdminUpdateBundleCommand nonPositiveQty = new(
            Guid.NewGuid().ToString(),
            "Valid",
            [new CreateBundleComponentCommand("recording-001", ProductType.DigitalRecording, 0)]);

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
            [new CreateBundleComponentCommand("therapy-001", ProductType.Therapy, 1)]);
        AdminUpdateBundleCommand nestedBundle = new(
            Guid.NewGuid().ToString(),
            "Valid",
            [new CreateBundleComponentCommand("bundle-001", ProductType.Bundle, 1)]);
        AdminUpdateBundleCommand outOfRange = new(
            Guid.NewGuid().ToString(),
            "Valid",
            [new CreateBundleComponentCommand("other-001", (ProductType)999, 1)]);

        Assert.That(Validator.Validate(therapy).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
        Assert.That(Validator.Validate(nestedBundle).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
        Assert.That(Validator.Validate(outOfRange).Errors.Select(e => e.ErrorMessage),
            Contains.Item(CatalogErrors.InvalidProductType));
    }
}
