using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.UseCases;

/// <summary>
/// Orchestrates external gateway product/price creation and atomic local catalog persistence.
/// </summary>
public interface IRegisterSellableProductUseCase
{
    Task<Result<Unit>> RegisterAsync(
        SellableItemRegistrationRequest request,
        CancellationToken cancellationToken);
}
