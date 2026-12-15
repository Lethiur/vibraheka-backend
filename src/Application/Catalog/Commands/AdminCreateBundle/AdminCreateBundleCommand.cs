using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Common.Interfaces;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

public sealed record AdminCreateBundleCommand(
    string Name,
    string Description,
    decimal Price,
    CurrencyIsoCode Currency,
    IReadOnlyCollection<BundleComponentInput> Components) : IRequest<Result<string>>, IRequireAdmin;
