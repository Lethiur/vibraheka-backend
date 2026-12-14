using NMoneys;
using Riok.Mapperly.Abstractions;
using VibraHeka.Application.Catalog.Commands.AdminCreateBundle;
using VibraHeka.Application.Catalog.Commands.AdminUpdateBundle;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Models;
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
    /// Maps a domain catalog bundle and its sellable item into the public OpenAPI response contract.
    /// </summary>
    public BundleCatalogResponse ToResponse(CatalogBundle entry) =>
        new()
        {
            Id = entry.Bundle.BundleID,
            Name = entry.Bundle.Name,
            Description = entry.Bundle.Description,
            IsActive = entry.Bundle.IsActive,
            Type = MapSellableItemType(entry.SellableItem.Type),
            SellableItemId = entry.SellableItem.SellableItemID,
            Prices = [.. entry.SellableItem.Prices.Select(ToPriceResponse)],
            Components = [.. entry.Bundle.Items.Select(ToComponentResponse)]
        };

    [MapProperty(nameof(SellableItemPriceEntity.SellableItemPriceID), nameof(BundlePriceResponse.Id))]
    [MapProperty([nameof(SellableItemPriceEntity.Amount), nameof(Money.Amount)], nameof(BundlePriceResponse.Amount))]
    [MapProperty([nameof(SellableItemPriceEntity.Amount), nameof(Money.CurrencyCode)], nameof(BundlePriceResponse.Currency), Use = nameof(MapCurrencyCodeToString))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.SellableItemID))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.ExternalProductID))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.ExternalPriceID))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.IsActive))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.Created))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.CreatedBy))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.LastModified))]
    [MapperIgnoreSource(nameof(SellableItemPriceEntity.LastModifiedBy))]
    private partial BundlePriceResponse ToPriceResponse(SellableItemPriceEntity price);

    /// <summary>
    /// Maps a domain bundle entity into the administrative bundle DTO without pricing data.
    /// </summary>
    [MapProperty(nameof(BundleEntity.ID), nameof(BundleDTO.Id))]
    [MapProperty(nameof(BundleEntity.Items), nameof(BundleDTO.Components))]
    [MapProperty(nameof(BundleEntity.Created), nameof(BundleDTO.CreatedAt))]
    [MapProperty(nameof(BundleEntity.LastModified), nameof(BundleDTO.LastUpdatedAt))]
    [MapperIgnoreSource(nameof(BundleEntity.BundleID))]
    [MapperIgnoreSource(nameof(BundleEntity.CreatedBy))]
    [MapperIgnoreSource(nameof(BundleEntity.LastModifiedBy))]
    public partial BundleDTO ToAdminResponse(BundleEntity entity);

    [MapProperty(nameof(BundleItemEntity.ReferenceID), nameof(BundleComponentResponse.ReferenceId))]
    [MapperIgnoreSource(nameof(BundleItemEntity.BundleItemID))]
    [MapperIgnoreSource(nameof(BundleItemEntity.BundleID))]
    [MapperIgnoreSource(nameof(BundleItemEntity.Created))]
    [MapperIgnoreSource(nameof(BundleItemEntity.CreatedBy))]
    [MapperIgnoreSource(nameof(BundleItemEntity.LastModified))]
    [MapperIgnoreSource(nameof(BundleItemEntity.LastModifiedBy))]
    private partial BundleComponentResponse ToComponentResponse(BundleItemEntity item);

    /// <summary>
    /// Maps a validated OpenAPI bundle creation request into an application command.
    /// </summary>
    [MapProperty(nameof(CreateBundleRequest.Currency), nameof(AdminCreateBundleCommand.Currency), Use = nameof(MapCurrencyCode))]
    public partial AdminCreateBundleCommand ToCommand(CreateBundleRequest request);

    /// <summary>
    /// Maps a bundle identifier and validated OpenAPI update request into an application command.
    /// </summary>
    public AdminUpdateBundleCommand ToUpdateCommand(
        string bundleId,
        UpdateBundleRequest request) =>
        MapToUpdateCommand(request, bundleId);

    private partial AdminUpdateBundleCommand MapToUpdateCommand(
        UpdateBundleRequest request,
        string bundleId);

    private static CurrencyIsoCode MapCurrencyCode(string currencyCode) =>
        Enum.TryParse<CurrencyIsoCode>(currencyCode, ignoreCase: true, out CurrencyIsoCode parsed)
            ? parsed
            : CurrencyIsoCode.XXX;

    private static string MapCurrencyCodeToString(CurrencyIsoCode currencyCode) =>
        currencyCode.ToString();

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
