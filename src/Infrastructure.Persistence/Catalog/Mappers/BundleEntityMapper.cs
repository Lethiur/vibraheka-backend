using Infrastructure.Persistence.Catalog.Models;
using Riok.Mapperly.Abstractions;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Mappers;

[Mapper]
public partial class BundleEntityMapper
{
    [MapProperty(nameof(BundleEntity.ID), nameof(BundleDBModel.BundleID))]
    [MapperIgnoreSource(nameof(BundleEntity.BundleID))]
    public partial BundleDBModel FromDomain(BundleEntity entity);

    [MapProperty(nameof(BundleDBModel.BundleID), nameof(BundleEntity.ID))]
    [MapperIgnoreTarget(nameof(BundleEntity.BundleID))]
    public partial BundleEntity ToDomain(BundleDBModel model);
    private partial BundleItemDBModel FromDomain(BundleItemEntity entity);
    private partial BundleItemEntity ToDomain(BundleItemDBModel model);
}
