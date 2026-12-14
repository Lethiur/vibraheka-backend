using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;

public sealed record AdminUpdateBundleCommand(
    string BundleId,
    string Name,
    string Description,
    IReadOnlyCollection<BundleComponentInput> Components)
    : IRequest<Result<Unit>>, IRequireAdmin;
