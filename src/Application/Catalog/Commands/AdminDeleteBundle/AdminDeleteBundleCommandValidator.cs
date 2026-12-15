using VibraHeka.Application.Common.Extensions.Validation;

namespace VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;

public sealed class AdminDeleteBundleCommandValidator : AbstractValidator<AdminDeleteBundleCommand>
{
    public AdminDeleteBundleCommandValidator()
    {
        RuleFor(command => command.BundleId).Cascade(CascadeMode.Stop).ValidProductId();
    }
}
