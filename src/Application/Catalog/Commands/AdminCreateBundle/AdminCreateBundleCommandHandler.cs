using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Catalog.Factories;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Application.Catalog.Services;
using VibraHeka.Application.Catalog.UseCases;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

/// <summary>
/// Validates component sellables and atomically persists a bundle with its independent one-time price.
/// </summary>
public sealed class AdminCreateBundleCommandHandler(
    IBundleComponentValidationService bundleComponentValidationService,
    IBundleWritePort bundleWritePort,
    IRegisterSellableProductUseCase registrationUseCase,
    ICurrentUserService currentUserService)
    : IRequestHandler<AdminCreateBundleCommand, Result<string>>
{
    public Task<Result<string>> Handle(AdminCreateBundleCommand request, CancellationToken cancellationToken)
    {
        return bundleComponentValidationService
            .ValidateActiveComponentsAsync(request.Components, cancellationToken)
            .Bind(_ =>
            {
                string bundleId = Guid.NewGuid().ToString();
                BundleEntity bundle = BundleFactory.Create(
                    bundleId,
                    request.Name,
                    request.Description,
                    request.Components,
                    currentUserService.UserId,
                    DateTimeOffset.UtcNow);

                SellableItemRegistrationRequest registrationRequest = new()
                {
                    GatewayProduct = bundle,
                    ReferenceId = bundleId,
                    Name = bundle.Name,
                    Type = SellableItemType.Bundle,
                    ProductType = ProductType.Bundle,
                    Price = new Money(request.Price, request.Currency),
                    Kind = PriceKind.OneTime,
                    AdditionalWriteOperations = [bundleWritePort.CreateBundle(bundle)]
                };

                return registrationUseCase.RegisterAsync(registrationRequest, cancellationToken)
                    .Map(_ => bundleId);
            });
    }
}
