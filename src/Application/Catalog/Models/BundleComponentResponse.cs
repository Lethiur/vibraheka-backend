using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Models;

public sealed record BundleComponentResponse(string ReferenceId, ProductType ProductType, int Quantity);

