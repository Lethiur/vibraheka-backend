using FluentValidation.Results;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminDeactivateProduct;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminDeactivateProduct;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminDeActivateProductCommandValidatorTest
{
    private AdminDeActivateProductCommandValidator _validator = default!;

    [SetUp]
    public void SetUp() => _validator = new AdminDeActivateProductCommandValidator();

    [Test]
    public void ShouldPassForValidCommand()
    {
        ValidationResult result = _validator.Validate(
            new AdminDeActivateProductCommand(ProductType.SubscriptionPlan, Guid.NewGuid().ToString()));
        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public void ShouldFailWhenProductIdIsEmpty()
    {
        ValidationResult result = _validator.Validate(
            new AdminDeActivateProductCommand(ProductType.SubscriptionPlan, ""));
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidProductId));
    }

    [Test]
    public void ShouldFailWhenProductTypeIsInvalid()
    {
        ValidationResult result = _validator.Validate(
            new AdminDeActivateProductCommand((ProductType)999, Guid.NewGuid().ToString()));
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidProductType));
    }
}
