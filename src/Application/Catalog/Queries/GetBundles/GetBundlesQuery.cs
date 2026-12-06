using CSharpFunctionalExtensions;
using MediatR;
using VibraHeka.Application.Catalog.Models;

namespace VibraHeka.Application.Catalog.Queries.GetBundles;

public sealed record GetBundlesQuery : IRequest<Result<IReadOnlyCollection<BundleCatalogResponse>>>;

