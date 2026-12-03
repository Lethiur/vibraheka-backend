using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateRecording;

public sealed record AdminUpdateRecordingCommand(
    string RecordingId,
    string Name,
    string Description,
    RecordingType Type,
    RecordingTier Tier) : IRequest<Result<Unit>>, IRequireAdmin;
