using VibraHeka.Domain.Catalog.Enums;

namespace VibraHeka.Application.Catalog.Models;

public sealed record BundlePriceResponse(
    string Id,
    decimal Amount,
    string Currency,
    PriceKind Kind,
    BillingInterval? BillingInterval);

