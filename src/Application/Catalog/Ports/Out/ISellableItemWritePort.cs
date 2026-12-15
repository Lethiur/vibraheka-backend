using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Ports.Out;

public interface ISellableItemWritePort
{
    ITransactionalWriteOperation CreateSellableItem(SellableItemEntity product);
    ITransactionalWriteOperation UpdateSellableItem(SellableItemEntity sellableItem);
}
