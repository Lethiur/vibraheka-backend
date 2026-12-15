using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Common.Extensions.Validation;

/// <summary>
/// Provides extension methods for bundle component collection and item validation using FluentValidation.
/// </summary>
public static class BundleValidationExtension
{
    /// <summary>
    /// Validates that a bundle contains at least one component and that all component references are unique per type.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the bundle components validation rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured validation rules.</returns>
    public static IRuleBuilderOptions<T, IReadOnlyCollection<BundleComponentInput>> ValidBundleComponents<T>(
        this IRuleBuilder<T, IReadOnlyCollection<BundleComponentInput>> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidBundleComponents)
            .Must(HaveUniqueComponents)
            .WithMessage(CatalogErrors.InvalidBundleComponents);
    }

    /// <summary>
    /// Validates the reference identifier, supported product type, and positive quantity of a single bundle component.
    /// </summary>
    /// <typeparam name="T">The type of the validating entity.</typeparam>
    /// <param name="ruleBuilder">The rule builder where the bundle component item rules are applied.</param>
    /// <returns>An IRuleBuilderOptions object containing the configured child validation rules.</returns>
    public static IRuleBuilderOptions<T, BundleComponentInput> ValidBundleComponent<T>(
        this IRuleBuilder<T, BundleComponentInput> ruleBuilder)
    {
        return ruleBuilder.ChildRules(component =>
        {
            component.RuleFor(item => item.ReferenceId)
                .NotEmpty()
                .WithMessage(CatalogErrors.InvalidBundleComponents);
            component.RuleFor(item => item.ProductType)
                .Must(IsSupportedBundleComponentType)
                .WithMessage(CatalogErrors.InvalidProductType);
            component.RuleFor(item => item.Quantity)
                .GreaterThan(0)
                .WithMessage(CatalogErrors.InvalidBundleComponents);
        });
    }

    private static bool HaveUniqueComponents(IReadOnlyCollection<BundleComponentInput>? components)
    {
        if (components is null)
        {
            return false;
        }

        HashSet<(string ReferenceId, ProductType ProductType)> seen = [];
        return components.All(component => seen.Add((component.ReferenceId, component.ProductType)));
    }

    private static bool IsSupportedBundleComponentType(ProductType type) =>
        type is ProductType.DigitalRecording or ProductType.SubscriptionPlan or ProductType.Event;
}
