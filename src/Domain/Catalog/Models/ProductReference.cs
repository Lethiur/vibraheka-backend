using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Domain.Catalog.Models;

/// <summary>
/// Identifies a catalog product without conflating equal reference IDs across product types.
/// </summary>
public sealed record ProductReference(ProductType ProductType, string ReferenceId);
