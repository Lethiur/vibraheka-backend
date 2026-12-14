using CSharpFunctionalExtensions;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Catalog.Entities;

namespace VibraHeka.Application.Catalog.Queries.AdminGetAllBundles;

public sealed record AdminGetAllBundlesQuery
    : IRequest<Result<IEnumerable<BundleEntity>>>, IRequireAdmin;
