using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

public sealed class AdminUpdateBundleCommandValidator : AbstractValidator<AdminUpdateBundleCommand>
{
    public AdminUpdateBundleCommandValidator()
    {
        RuleFor(command => command.BundleId).Cascade(CascadeMode.Stop).ValidProductId();
        RuleFor(command => command.Name).Cascade(CascadeMode.Stop).ValidProductName();
        RuleFor(command => command.Description).Cascade(CascadeMode.Stop).ValidProductDescription();
        RuleFor(command => command.Components).Cascade(CascadeMode.Stop).ValidBundleComponents();
        RuleForEach(command => command.Components).ValidBundleComponent();
    }
}
