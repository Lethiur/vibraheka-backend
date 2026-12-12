using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Catalog.Models;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

/// <summary>
/// Validates component sellables and atomically persists a bundle with its independent one-time price.
/// </summary>
public sealed class AdminCreateBundleCommandHandler(
    ISellableItemPort sellableItemPort,
    IBundleWritePort bundleWritePort,
    ISellableItemRegistrationService registrationService,
    ICurrentUserService currentUserService)
    : IRequestHandler<AdminCreateBundleCommand, Result<string>>
{
    public async Task<Result<string>> Handle(AdminCreateBundleCommand request, CancellationToken cancellationToken)
    {
        ProductReference[] distinctProductReferences = request.Components
            .Select(component => new ProductReference(component.ProductType, component.ReferenceId))
            .Distinct()
            .ToArray();

        Result<IReadOnlyCollection<SellableItemEntity>> sellablesResult =
            await sellableItemPort.GetSellableItemsByProductReferencesAsync(
                distinctProductReferences, cancellationToken);
        if (sellablesResult.IsFailure)
        {
            return Result.Failure<string>(sellablesResult.Error);
        }

        HashSet<ProductReference> activeReferences = distinctProductReferences
            .Where(reference => sellablesResult.Value.Any(item =>
                item.IsActive &&
                item.ProductType == reference.ProductType &&
                item.ReferenceID == reference.ReferenceId))
            .ToHashSet();
        if (distinctProductReferences.Any(reference => !activeReferences.Contains(reference)))
        {
            return Result.Failure<string>(CatalogErrors.SellableItemNotFound);
        }

        string bundleId = Guid.NewGuid().ToString();
        DateTime now = DateTime.UtcNow;
        BundleEntity bundle = new()
        {
            BundleID = bundleId,
            Name = request.Name,
            Description = request.Name,
            IsActive = true,
            Created = now,
            CreatedBy = currentUserService.UserId,
            LastModified = now,
            LastModifiedBy = currentUserService.UserId,
            Items = request.Components.Select(component => new BundleItemEntity
            {
                BundleItemID = Guid.NewGuid().ToString(),
                BundleID = bundleId,
                ReferenceID = component.ReferenceId,
                ProductType = component.ProductType,
                Quantity = component.Quantity,
                Created = now,
                CreatedBy = currentUserService.UserId,
                LastModified = now,
                LastModifiedBy = currentUserService.UserId
            }).ToList()
        };

        SellableItemRegistrationRequest registrationRequest = new()
        {
            GatewayProduct = bundle,
            ReferenceId = bundleId,
            Name = request.Name,
            Type = SellableItemType.Bundle,
            ProductType = ProductType.Bundle,
            Price = new Money(request.Price, request.Currency),
            Kind = PriceKind.OneTime,
            AdditionalWriteOperations = [bundleWritePort.CreateBundle(bundle)]
        };

        Result<Unit> registrationResult = await registrationService.RegisterAsync(registrationRequest, cancellationToken);

        return registrationResult.Map(_ => bundleId);
    }
}
