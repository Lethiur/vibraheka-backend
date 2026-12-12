using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Ports.Out;

/// <summary>
/// Produces a transactional write operation for a recording entity.
/// </summary>
public interface IRecordingWritePort
{
    ITransactionalWriteOperation CreateRecording(RecordingEntity recording);
    ITransactionalWriteOperation UpdateRecording(RecordingEntity recording);
}
