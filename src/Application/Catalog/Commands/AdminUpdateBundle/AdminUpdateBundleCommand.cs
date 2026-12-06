using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

public sealed record AdminUpdateBundleCommand(
    string BundleId,
    string Name,
    IReadOnlyCollection<CreateBundleComponentCommand> Components)
    : IRequest<Result<Unit>>, IRequireAdmin;
