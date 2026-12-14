using VibraHeka.Application.Catalog.Models;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Factories;

/// <summary>
/// Builds and updates <see cref="BundleEntity"/> aggregates from application command inputs.
/// </summary>
public static class BundleFactory
{
    public static BundleEntity Create(
        string bundleId,
        string name,
        string description,
        IReadOnlyCollection<BundleComponentInput> components,
        string? createdBy,
        DateTimeOffset now)
    {
        string actor = createdBy ?? string.Empty;
        return new BundleEntity
        {
            BundleID = bundleId,
            Name = name.Trim(),
            Description = description.Trim(),
            IsActive = true,
            Created = now,
            CreatedBy = actor,
            LastModified = now,
            LastModifiedBy = actor,
            Items = CreateItems(bundleId, components, actor, now)
        };
    }

    public static BundleEntity CreateUpdated(
        BundleEntity existing,
        string name,
        string description,
        IReadOnlyCollection<BundleComponentInput> components,
        string? modifiedBy,
        DateTimeOffset now)
    {
        string actor = modifiedBy ?? string.Empty;
        return new BundleEntity
        {
            BundleID = existing.BundleID,
            Name = name.Trim(),
            Description = description.Trim(),
            IsActive = existing.IsActive,
            Created = existing.Created,
            CreatedBy = existing.CreatedBy,
            LastModified = now,
            LastModifiedBy = actor,
            Items = CreateItems(existing.BundleID, components, actor, now)
        };
    }

    private static List<BundleItemEntity> CreateItems(
        string bundleId,
        IReadOnlyCollection<BundleComponentInput> components,
        string actor,
        DateTimeOffset now) =>
        components.Select(component => new BundleItemEntity
        {
            BundleItemID = Guid.NewGuid().ToString(),
            BundleID = bundleId,
            ReferenceID = component.ReferenceId,
            ProductType = component.ProductType,
            Quantity = component.Quantity,
            Created = now,
            CreatedBy = actor,
            LastModified = now,
            LastModifiedBy = actor
        }).ToList();
}
