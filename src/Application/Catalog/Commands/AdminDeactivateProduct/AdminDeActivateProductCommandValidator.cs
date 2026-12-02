using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminDeactivateProduct;

public class AdminDeActivateProductCommandValidator : AbstractValidator<AdminDeActivateProductCommand>
{
    public AdminDeActivateProductCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductID)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithMessage(CatalogErrors.InvalidProductId);

        RuleFor(x => x.Type)
            .Cascade(CascadeMode.Stop)
            .IsInEnum()
            .WithMessage(CatalogErrors.InvalidProductType);
    }
}
