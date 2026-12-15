using NMoneys;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Common.Extensions.Validation;

/// <summary>
/// Provides extension methods for catalog product and pricing validation using FluentValidation.
/// </summary>
public static class CatalogValidationExtension
{
    /// <summary>
    /// Validates that a catalog product identifier is a non-empty, non-zero GUID string.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the product identifier validation rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rules.</returns>
    public static IRuleBuilderOptions<T, string> ValidProductId<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductId)
            .Must(id => Guid.TryParse(id, out Guid parsed) && parsed != Guid.Empty)
            .WithMessage(CatalogErrors.InvalidProductId);
    }

    /// <summary>
    /// Validates that a catalog product name is non-empty and within the maximum allowed length.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the product name validation rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rules.</returns>
    public static IRuleBuilderOptions<T, string> ValidProductName<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductName)
            .MaximumLength(200)
            .WithMessage(CatalogErrors.InvalidProductName);
    }

    /// <summary>
    /// Validates that a catalog product description is non-empty, has at least three trimmed characters,
    /// and does not exceed the maximum allowed length.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the product description validation rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rules.</returns>
    public static IRuleBuilderOptions<T, string> ValidProductDescription<T>(this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .MaximumLength(2000)
            .WithMessage(CatalogErrors.InvalidProductDescription);
    }

    /// <summary>
    /// Validates that a catalog product price is zero or greater.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the product price validation rule is applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rule.</returns>
    public static IRuleBuilderOptions<T, decimal> ValidProductPrice<T>(this IRuleBuilder<T, decimal> ruleBuilder)
    {
        return ruleBuilder
            .GreaterThanOrEqualTo(0)
            .WithMessage(CatalogErrors.InvalidPrice);
    }

    /// <summary>
    /// Validates that a currency code is a defined ISO currency other than the undefined currency.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the currency validation rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rules.</returns>
    public static IRuleBuilderOptions<T, CurrencyIsoCode> ValidCurrency<T>(
        this IRuleBuilder<T, CurrencyIsoCode> ruleBuilder)
    {
        return ruleBuilder
            .IsInEnum()
            .WithMessage(CatalogErrors.InvalidCurrency)
            .NotEqual(CurrencyIsoCode.XXX)
            .WithMessage(CatalogErrors.InvalidCurrency);
    }
}
