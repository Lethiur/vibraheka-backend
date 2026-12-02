using NMoneys;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminAddSubscriptionPlan;

public class AdminAddSubscriptionPlanCommandValidator : AbstractValidator<AdminAddSubscriptionPlanCommand>
{
    public AdminAddSubscriptionPlanCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductName)
            .MinimumLength(3)
            .WithMessage(CatalogErrors.InvalidProductName)
            .MaximumLength(200)
            .WithMessage(CatalogErrors.InvalidProductName);

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .MinimumLength(3)
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .MaximumLength(2000)
            .WithMessage(CatalogErrors.InvalidProductDescription);

        RuleFor(x => x.Price)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(0)
            .WithMessage(CatalogErrors.InvalidPrice);

        RuleFor(x => x.Interval)
            .Cascade(CascadeMode.Stop)
            .IsInEnum()
            .WithMessage(CatalogErrors.InvalidBillingInterval);

        RuleFor(x => x.CurrencyCode)
            .Cascade(CascadeMode.Stop)
            .IsInEnum()
            .WithMessage(CatalogErrors.InvalidCurrency)
            .NotEqual(CurrencyIsoCode.XXX)
            .WithMessage(CatalogErrors.InvalidCurrency);
    }
}
