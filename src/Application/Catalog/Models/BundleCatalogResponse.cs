using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Models;

/// <summary>
/// Public catalog representation of a bundle and its active sellable prices.
/// </summary>
public sealed record BundleCatalogResponse(
    string Id,
    string Name,
    bool IsActive,
    SellableItemType Type,
    string SellableItemId,
    IReadOnlyCollection<BundlePriceResponse> Prices,
    IReadOnlyCollection<BundleComponentResponse> Components);

