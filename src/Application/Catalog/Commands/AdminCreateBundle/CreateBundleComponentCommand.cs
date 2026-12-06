using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Commands.AdminCreateBundle;

public sealed record CreateBundleComponentCommand(string ReferenceId, ProductType ProductType, int Quantity);
