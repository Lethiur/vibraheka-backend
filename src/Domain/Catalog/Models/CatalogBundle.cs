using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Domain.Catalog.Models;

/// <summary>
/// Combines a bundle domain entity with its corresponding sellable item and active prices.
/// </summary>
public sealed record CatalogBundle(
    BundleEntity Bundle,
    SellableItemEntity SellableItem);
