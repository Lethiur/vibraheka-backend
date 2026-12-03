using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateSubscriptionPlan;

public class AdminUpdateSubscriptionPlanCommandValidator : AbstractValidator<AdminUpdateSubscriptionPlanCommand>
{
    public AdminUpdateSubscriptionPlanCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.SubscriptionPlanId)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductId)
            .Must(id => Guid.TryParse(id, out Guid parsed) && parsed != Guid.Empty)
            .WithMessage(CatalogErrors.InvalidProductId);

        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductName)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(CatalogErrors.InvalidProductName)
            .MaximumLength(200)
            .WithMessage(CatalogErrors.InvalidProductName);

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .Must(v => !string.IsNullOrWhiteSpace(v) && v.Trim().Length >= 3)
            .WithMessage(CatalogErrors.InvalidProductDescription)
            .MaximumLength(2000)
            .WithMessage(CatalogErrors.InvalidProductDescription);
    }
}
