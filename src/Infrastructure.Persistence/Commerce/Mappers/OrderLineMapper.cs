using Infrastructure.Persistence.Commerce.Models;
using Riok.Mapperly.Abstractions;
using VibraHeka.Domain.Commerce.Entities;

namespace Infrastructure.Persistence.Commerce.Mappers;

[Mapper]
public partial class OrderLineMapper
{
    public partial OrderLineDBModel FromDomain(OrderLineEntity entity);

    public partial OrderLineEntity ToDomain(OrderLineDBModel entity);

    private partial OrderLineComponentDBModel FromDomain(OrderLineComponentEntity entity);

    private partial OrderLineComponentEntity ToDomain(OrderLineComponentDBModel entity);
}
