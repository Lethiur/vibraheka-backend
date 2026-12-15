using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

public sealed class AdminCreateBundleCommandValidator : AbstractValidator<AdminCreateBundleCommand>
{
    public AdminCreateBundleCommandValidator()
    {
        RuleFor(command => command.Name).Cascade(CascadeMode.Stop).ValidProductName();
        RuleFor(command => command.Description).Cascade(CascadeMode.Stop).ValidProductDescription();
        RuleFor(command => command.Price).ValidProductPrice();
        RuleFor(command => command.Currency).ValidCurrency();
        RuleFor(command => command.Components).Cascade(CascadeMode.Stop).ValidBundleComponents();
        RuleForEach(command => command.Components).ValidBundleComponent();
    }
}
