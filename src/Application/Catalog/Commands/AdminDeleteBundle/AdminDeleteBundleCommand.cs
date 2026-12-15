using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminDeleteBundle;

public sealed record AdminDeleteBundleCommand(string BundleId) : IRequest<Result<Unit>>, IRequireAdmin;
