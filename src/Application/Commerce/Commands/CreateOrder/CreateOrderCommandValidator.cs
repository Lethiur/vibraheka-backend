using VibraHeka.Domain.Commerce.Errors;

namespace VibraHeka.Application.Commerce.Commands.CreateOrder;

public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.dto)
            .NotNull()
            .WithErrorCode(CommerceErrors.InvalidOrder)
            .WithMessage(CommerceErrors.InvalidOrder);

        RuleFor(x => x.dto.IdempotencyKey)
            .Must(IsNotBlankOrEmptyGuid)
            .WithErrorCode(CommerceErrors.InvalidOrder)
            .WithMessage(CommerceErrors.InvalidOrder);

        RuleFor(x => x.dto.OrderLines)
            .NotEmpty()
            .WithErrorCode(CommerceErrors.InvalidOrderLines)
            .WithMessage(CommerceErrors.InvalidOrderLines);

        RuleForEach(x => x.dto.OrderLines).ChildRules(line =>
        {
            line.RuleFor(l => l.SellableItemID)
                .Must(IsNotBlankOrEmptyGuid)
                .WithErrorCode(CommerceErrors.InvalidOrderLines)
                .WithMessage(CommerceErrors.InvalidOrderLines);

            line.RuleFor(l => l.SellableItemPriceID)
                .Must(IsNotBlankOrEmptyGuid)
                .WithErrorCode(CommerceErrors.InvalidOrderLines)
                .WithMessage(CommerceErrors.InvalidOrderLines);

            line.RuleFor(l => l.Quantity)
                .GreaterThan(0)
                .WithErrorCode(CommerceErrors.InvalidOrderLines)
                .WithMessage(CommerceErrors.InvalidOrderLines);
        });
    }

    private static bool IsNotBlankOrEmptyGuid(string value) =>
        !string.IsNullOrWhiteSpace(value) &&
        (!Guid.TryParse(value, out Guid parsedValue) || parsedValue != Guid.Empty);
}

