using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Models;

public sealed record BundleComponentInput(string ReferenceId, ProductType ProductType, int Quantity);
