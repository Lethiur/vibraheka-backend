using Amazon.DynamoDBv2.DataModel;
using Infrastructure.Persistence.Catalog.Mappers;
using Infrastructure.Persistence.Catalog.Models;
using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;

namespace Infrastructure.Persistence.Catalog.Adapters;

/// <summary>
/// DynamoDB transactional write adapter for catalog bundles.
/// </summary>
public class BundleWriteAdapter(
    BundleEntityMapper mapper,
    IDynamoDBContext context) : IBundleWritePort
{
    public ITransactionalWriteOperation CreateBundle(BundleEntity bundle)
    {
        BundleDBModel model = mapper.FromDomain(bundle);
        ITransactWrite<BundleDBModel> transaction =
            context.CreateTransactWrite<BundleDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }

    public ITransactionalWriteOperation UpdateBundle(BundleEntity bundle)
    {
        BundleDBModel model = mapper.FromDomain(bundle);
        ITransactWrite<BundleDBModel> transaction = context.CreateTransactWrite<BundleDBModel>();
        transaction.AddSaveItem(model);
        return new DynamoTransactionalWriteOperation(transaction);
    }
}
