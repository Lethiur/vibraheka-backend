using NMoneys;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

public sealed class AdminCreateBundleCommandValidator : AbstractValidator<AdminCreateBundleCommand>
{
    public AdminCreateBundleCommandValidator()
    {
        RuleFor(command => command.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductName)
            .MaximumLength(200)
            .WithMessage(CatalogErrors.InvalidProductName);
        RuleFor(command => command.Price)
            .GreaterThanOrEqualTo(0)
            .WithMessage(CatalogErrors.InvalidPrice);
        RuleFor(command => command.Currency)
            .IsInEnum()
            .WithMessage(CatalogErrors.InvalidCurrency)
            .NotEqual(CurrencyIsoCode.XXX)
            .WithMessage(CatalogErrors.InvalidCurrency);
        RuleFor(command => command.Components)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidBundleComponents)
            .Must(components =>
            {
                HashSet<(string ReferenceId, ProductType ProductType)> seen = [];
                return components.All(component => seen.Add((component.ReferenceId, component.ProductType)));
            })
            .WithMessage(CatalogErrors.InvalidBundleComponents);
        RuleForEach(command => command.Components).ChildRules(component =>
        {
            component.RuleFor(item => item.ReferenceId)
                .NotEmpty()
                .WithMessage(CatalogErrors.InvalidBundleComponents);
            component.RuleFor(item => item.ProductType)
                .Must(type => type is ProductType.DigitalRecording or ProductType.SubscriptionPlan or ProductType.Event)
                .WithMessage(CatalogErrors.InvalidProductType);
            component.RuleFor(item => item.Quantity)
                .GreaterThan(0)
                .WithMessage(CatalogErrors.InvalidBundleComponents);
        });
    }
}
