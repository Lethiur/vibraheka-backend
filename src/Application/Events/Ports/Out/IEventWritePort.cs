using VibraHeka.Application.Abstractions.Transactions;
using VibraHeka.Domain.Events.Entities;

namespace VibraHeka.Application.Events.Ports.Out;

/// <summary>
/// Produces transactional write operations for catalog events.
/// </summary>
public interface IEventWritePort
{
    ITransactionalWriteOperation UpdateEvent(EventEntity eventEntity);
}
