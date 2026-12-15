using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Ports.Out;

/// <summary>
/// Produces transactional write operations for catalog bundle aggregates.
/// </summary>
public interface IBundleWritePort
{
    ITransactionalWriteOperation CreateBundle(BundleEntity bundle);
    ITransactionalWriteOperation UpdateBundle(BundleEntity bundle);
}
