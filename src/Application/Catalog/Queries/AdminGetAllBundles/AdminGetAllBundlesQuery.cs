using CSharpFunctionalExtensions;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;

public sealed record AdminGetAllBundlesQuery
    : IRequest<Result<IReadOnlyCollection<BundleCatalogResponse>>>, IRequireAdmin;
