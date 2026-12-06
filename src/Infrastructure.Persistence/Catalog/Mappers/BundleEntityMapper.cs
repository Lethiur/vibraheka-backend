using Infrastructure.Persistence.Catalog.Models;
using Riok.Mapperly.Abstractions;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Mappers;

[Mapper]
public partial class BundleEntityMapper
{
    public partial BundleDBModel FromDomain(BundleEntity entity);
    public partial BundleEntity ToDomain(BundleDBModel model);
    private partial BundleItemDBModel FromDomain(BundleItemEntity entity);
    private partial BundleItemEntity ToDomain(BundleItemDBModel model);
}
