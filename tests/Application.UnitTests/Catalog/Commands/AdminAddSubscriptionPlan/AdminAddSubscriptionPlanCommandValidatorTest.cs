using System.ComponentModel;
using FluentValidation.Results;
using NMoneys;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.UnitTests.Catalog.Commands.AdminAddSubscriptionPlan;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class AdminAddSubscriptionPlanCommandValidatorTest
{
    private AdminAddSubscriptionPlanCommandValidator _validator = default!;

    [SetUp]
    public void SetUp()
    {
        _validator = new AdminAddSubscriptionPlanCommandValidator();
    }

    [Test]
    [DisplayName("Should pass validation for a valid AdminAddSubscriptionPlanCommand")]
    public void ShouldPassValidationForValidCommand()
    {
        AdminAddSubscriptionPlanCommand command = new(
            "Plan Premium",
            "Acceso total a todas las clases y grabaciones",
            19.99m,
            BillingInterval.Monthly,
            CurrencyIsoCode.EUR,
            true);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.True);
    }

    [TestCase("")]
    [TestCase("ab")]
    public void ShouldFailWithInvalidNameWhenNameIsInvalid(string invalidName)
    {
        AdminAddSubscriptionPlanCommand command = new(
            invalidName,
            "Descripcion valida del plan",
            19.99m,
            BillingInterval.Monthly,
            CurrencyIsoCode.EUR,
            false);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidProductName));
    }

    [TestCase("")]
    [TestCase("ab")]
    public void ShouldFailWithInvalidDescriptionWhenDescriptionIsInvalid(string invalidDescription)
    {
        AdminAddSubscriptionPlanCommand command = new(
            "Plan Valido",
            invalidDescription,
            19.99m,
            BillingInterval.Monthly,
            CurrencyIsoCode.EUR,
            false);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidProductDescription));
    }

    [Test]
    [DisplayName("Should fail with InvalidPrice when price is negative")]
    public void ShouldFailWithInvalidPriceWhenPriceIsNegative()
    {
        AdminAddSubscriptionPlanCommand command = new(
            "Plan Valido",
            "Descripcion valida del plan",
            -1m,
            BillingInterval.Monthly,
            CurrencyIsoCode.EUR,
            false);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidPrice));
    }

    [Test]
    [DisplayName("Should fail with InvalidBillingInterval when interval is not a valid enum value")]
    public void ShouldFailWithInvalidBillingIntervalWhenIntervalIsInvalid()
    {
        AdminAddSubscriptionPlanCommand command = new(
            "Plan Valido",
            "Descripcion valida del plan",
            10m,
            (BillingInterval)999,
            CurrencyIsoCode.EUR,
            false);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidBillingInterval));
    }

    [Test]
    [DisplayName("Should fail with InvalidCurrency when currency is XXX")]
    public void ShouldFailWithInvalidCurrencyWhenCurrencyIsXxx()
    {
        AdminAddSubscriptionPlanCommand command = new(
            "Plan Valido",
            "Descripcion valida del plan",
            10m,
            BillingInterval.Yearly,
            CurrencyIsoCode.XXX,
            false);

        ValidationResult result = _validator.Validate(command);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.ErrorMessage), Contains.Item(CatalogErrors.InvalidCurrency));
    }
}
