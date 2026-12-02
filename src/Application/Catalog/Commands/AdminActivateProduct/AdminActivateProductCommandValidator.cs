using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Application.Catalog.Commands.AdminActivateProduct;

public class AdminActivateProductCommandValidator : AbstractValidator<AdminActivateProductCommand>
{
    public AdminActivateProductCommandValidator()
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
