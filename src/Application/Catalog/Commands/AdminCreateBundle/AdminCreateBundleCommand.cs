using CSharpFunctionalExtensions;
using NMoneys;
using VibraHeka.Application.Common.Interfaces;
using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

public sealed record AdminCreateBundleCommand(
    string Name,
    decimal Price,
    CurrencyIsoCode Currency,
    IReadOnlyCollection<CreateBundleComponentCommand> Components) : IRequest<Result<string>>, IRequireAdmin;
