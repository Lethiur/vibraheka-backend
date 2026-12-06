using NMoneys;
using Riok.Mapperly.Abstractions;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Web.Catalog.Bundles.Controllers;
using DomainBillingInterval = VibraHeka.Domain.Catalog.Enums.BillingInterval;
using DomainPriceKind = VibraHeka.Domain.Catalog.Enums.PriceKind;
using DomainProductType = VibraHeka.Domain.Catalog.Enums.ProductType;
using DomainSellableItemType = VibraHeka.Domain.Catalog.Enums.SellableItemType;

namespace VibraHeka.Web.Controllers.Catalog.Bundles;

/// <summary>
/// Converts between OpenAPI-generated bundle contracts and application models/commands.
/// </summary>
[Mapper]
public partial class BundleMapper
{
    /// <summary>
    /// Maps a catalog bundle while preserving the public OpenAPI response contract.
    /// </summary>
    public partial BundleCatalogResponse ToResponse(
        VibraHeka.Application.Catalog.Models.BundleCatalogResponse bundle);

    /// <summary>
    /// Maps a validated OpenAPI bundle creation request into an application command.
    /// </summary>
    [MapProperty(nameof(CreateBundleRequest.Currency), nameof(AdminCreateBundleCommand.Currency), Use = nameof(MapCurrencyCode))]
    public partial AdminCreateBundleCommand ToCommand(CreateBundleRequest request);

    private static CurrencyIsoCode MapCurrencyCode(string currencyCode) =>
        Enum.TryParse<CurrencyIsoCode>(currencyCode, ignoreCase: true, out CurrencyIsoCode parsed)
            ? parsed
            : CurrencyIsoCode.XXX;

    private static SellableItemType MapSellableItemType(DomainSellableItemType type) => type switch
    {
        DomainSellableItemType.Product => SellableItemType.Product,
        DomainSellableItemType.Bundle => SellableItemType.Bundle,
        DomainSellableItemType.SubscriptionPlan => SellableItemType.SubscriptionPlan,
        _ => SellableItemType.Bundle
    };

    private static PriceKind MapPriceKind(DomainPriceKind kind) => kind switch
    {
        DomainPriceKind.Recurring => PriceKind.Recurring,
        _ => PriceKind.OneTime
    };

    private static BillingInterval? MapBillingInterval(DomainBillingInterval? interval) => interval switch
    {
        DomainBillingInterval.Yearly => BillingInterval.Year,
        DomainBillingInterval.Monthly => BillingInterval.Monthly,
        _ => null
    };

    private static CatalogProductType MapCatalogProductType(DomainProductType type) => type switch
    {
        DomainProductType.DigitalRecording => CatalogProductType.DigitalRecording,
        DomainProductType.Therapy => CatalogProductType.Therapy,
        DomainProductType.SubscriptionPlan => CatalogProductType.SubscriptionPlan,
        DomainProductType.Event => CatalogProductType.Event,
        _ => CatalogProductType.DigitalRecording
    };

    private static DomainProductType MapDomainProductType(CatalogProductType type) => type switch
    {
        CatalogProductType.DigitalRecording => DomainProductType.DigitalRecording,
        CatalogProductType.Therapy => DomainProductType.Therapy,
        CatalogProductType.SubscriptionPlan => DomainProductType.SubscriptionPlan,
        CatalogProductType.Event => DomainProductType.Event,
        _ => (DomainProductType)type
    };
}
