using System.ComponentModel;
using System.Net;
using System.Net.Http.Json;
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using Infrastructure.Persistence.Catalog.Models;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Models;
using VibraHeka.Application.Catalog.Ports.Out;
using VibraHeka.Domain.Catalog.Entities;
using VibraHeka.Domain.Catalog.Enums;
using VibraHeka.Domain.Catalog.Errors;
using VibraHeka.Domain.Catalog.Ports.Out;
using VibraHeka.Web.AcceptanceTests.Utils;
using WebBundles = VibraHeka.Web.Catalog.Bundles.Controllers;
using WebPricing = VibraHeka.Web.Catalog.Pricing.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Catalog;

[TestFixture]
[NUnit.Framework.Category("Acceptance")]
public sealed class BundleTest : GenericCatalogAcceptanceTest
{
    private const string BundlesEndpoint = "/api/v1/catalog/bundles";
    private const string AdminCreateBundleEndpoint = "/api/v1/catalog/bundles/admin";
    private const string AdminPricesEndpoint = "/api/v1/catalog/prices/admin";

    private readonly List<string> CreatedBundleIds = [];
    private readonly List<string> SeededSellableItemIds = [];

    [TearDown]
    public async Task TearDownBundleArtifacts()
    {
        if (CreatedBundleIds.Count == 0 && SeededSellableItemIds.Count == 0)
        {
            return;
        }

        IDynamoDBContext dynamoContext = GetObjectFromFactory<IDynamoDBContext>();
        ISellableItemPort sellableItemPort = GetObjectFromFactory<ISellableItemPort>();
        IProductCreationWritePort productCreationWritePort = GetObjectFromFactory<IProductCreationWritePort>();

        foreach (string bundleId in CreatedBundleIds)
        {
            try
            {
                Result<SellableItemEntity> sellableResult =
                    await sellableItemPort.GetSellableItemByReferenceAsync(bundleId, CancellationToken.None);
                if (sellableResult.IsSuccess)
                {
                    SellableItemEntity sellable = sellableResult.Value;
                    foreach (SellableItemPriceEntity price in sellable.Prices)
                    {
                        if (!string.IsNullOrWhiteSpace(sellable.ExternalProductID) &&
                            !string.IsNullOrWhiteSpace(price.ExternalPriceID))
                        {
                            await productCreationWritePort.DeleteProductInGatewayAsync(
                                new ProductGatewayCreatedResponseModel
                                {
                                    ProductGatewayID = sellable.ExternalProductID,
                                    ProductGatewayPriceID = price.ExternalPriceID
                                },
                                CancellationToken.None);
                        }

                        await dynamoContext.DeleteAsync<SellableItemPriceDBModel>(price.SellableItemPriceID);
                    }

                    await dynamoContext.DeleteAsync<SellableItemDBModel>(sellable.SellableItemID);
                }
            }
            finally
            {
                await dynamoContext.DeleteAsync<BundleDBModel>(bundleId);
            }
        }

        foreach (string seededSellableItemId in SeededSellableItemIds)
        {
            await dynamoContext.DeleteAsync<SellableItemDBModel>(seededSellableItemId);
        }

        CreatedBundleIds.Clear();
        SeededSellableItemIds.Clear();
    }

    [Test]
    [DisplayName("Should return unauthorized when requesting the bundle catalog without authentication")]
    public async Task ShouldReturnUnauthorizedWhenRequestingBundleCatalogWithoutAuthentication()
    {
        // Given: the anonymous client has no bearer token.
        RemoveAuthHeader();

        // When / Then: requesting the bundle catalog returns 401 Unauthorized.
        await PerformCallAndExpectStatusCode(() => Client.GetAsync(BundlesEndpoint), HttpStatusCode.Unauthorized);
    }

    [Test]
    [DisplayName("Should return the bundle catalog when authenticated")]
    public async Task ShouldReturnBundleCatalogWhenAuthenticated()
    {
        // Given: an authenticated user client.
        await AuthenticateAsNewUser();

        // When: the bundle catalog endpoint is requested.
        List<WebBundles.BundleCatalogResponse> bundles =
            await PerformCallAndRetrieveContent<List<WebBundles.BundleCatalogResponse>>(
                () => Client.GetAsync(BundlesEndpoint));

        // Then: the endpoint responds with a valid contract list.
        Assert.That(bundles, Is.Not.Null);
        if (bundles.Count > 0)
        {
            WebBundles.BundleCatalogResponse firstBundle = bundles[0];
            Assert.That(firstBundle.Id, Is.Not.Null.And.Not.Empty);
            Assert.That(firstBundle.Components, Is.Not.Null);
        }
    }

    [Test]
    [DisplayName("Should return unauthorized when creating a bundle without authentication")]
    public async Task ShouldReturnUnauthorizedWhenCreatingBundleWithoutAuthentication()
    {
        // Given: no bearer token.
        RemoveAuthHeader();
        WebBundles.CreateBundleRequest payload = BuildValidCreateBundleRequest("acceptance-unauth-component");

        // When / Then: creating a bundle returns 401 Unauthorized.
        await PerformCallAndExpectStatusCode(
            () => Client.PutAsJsonAsync(AdminCreateBundleEndpoint, payload),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    [DisplayName("Should return forbidden when a non-admin user tries to create a bundle")]
    public async Task ShouldReturnForbiddenWhenNonAdminCreatesBundle()
    {
        // Given: an authenticated standard (non-admin) user.
        await AuthenticateAsNewUser();
        WebBundles.CreateBundleRequest payload = BuildValidCreateBundleRequest("acceptance-nonadmin-component");

        // When / Then: AdminAuthorizationBehaviour rejects the request with 403 Forbidden.
        await PerformCallAndExpectStatusCode(
            () => Client.PutAsJsonAsync(AdminCreateBundleEndpoint, payload),
            HttpStatusCode.Forbidden);
    }

    [Test]
    [DisplayName("Should reject an invalid admin bundle payload with CAT-021")]
    public async Task ShouldRejectInvalidAdminBundlePayload()
    {
        // Given: an authenticated administrator sends a bundle without components.
        await AuthenticateAsNewAdmin();
        WebBundles.CreateBundleRequest invalidPayload = new()
        {
            Name = "Invalid bundle",
            Description = "Invalid bundle description",
            Price = 10,
            Currency = "EUR",
            Components = []
        };

        // When / Then: validation rejects the request with CAT-021 before persistence.
        await PerformCallAndExpectError(
            () => Client.PutAsJsonAsync(AdminCreateBundleEndpoint, invalidPayload),
            CatalogErrors.InvalidBundleComponents);
    }

    [Test]
    [DisplayName("Should reject invalid productType in JSON payload with BadRequest CAT-021 instead of 500")]
    public async Task ShouldRejectInvalidProductTypeInJsonPayload()
    {
        // Given: an authenticated administrator sends a malformed/unsupported productType string.
        await AuthenticateAsNewAdmin();
        object invalidJsonPayload = new
        {
            name = "Broken contract bundle",
            description = "Broken contract bundle description",
            price = 10,
            currency = "EUR",
            components = new[]
            {
                new
                {
                    referenceId = "some-ref",
                    productType = "product",
                    quantity = 1
                }
            }
        };

        // When / Then: the null/ModelState guard returns 400 CAT-021 instead of a 500 NullReferenceException.
        await PerformCallAndExpectError(
            () => Client.PutAsJsonAsync(AdminCreateBundleEndpoint, invalidJsonPayload),
            CatalogErrors.InvalidBundleComponents);
    }

    [Test]
    [DisplayName("Should create a bundle when an administrator submits a valid payload")]
    public async Task ShouldCreateBundleWithValidAdminPayload()
    {
        // Given: an authenticated administrator and an active sellable component in DynamoDB.
        await AuthenticateAsNewAdmin();
        string componentReferenceId = $"acceptance-recording-{Guid.NewGuid()}";
        string seededSellableItemId = $"sellable-acceptance-{Guid.NewGuid()}";
        IDynamoDBContext dynamoContext = GetObjectFromFactory<IDynamoDBContext>();
        await dynamoContext.SaveAsync(new SellableItemDBModel
        {
            SellableItemID = seededSellableItemId,
            ReferenceID = componentReferenceId,
            ProductType = ProductType.DigitalRecording,
            Type = SellableItemType.Product,
            ExternalProductID = $"prod_acceptance_{Guid.NewGuid():N}",
            Name = "Acceptance bundle component",
            IsActive = true,
            Created = DateTimeOffset.UtcNow,
            LastModified = DateTimeOffset.UtcNow,
            CreatedBy = "acceptance-test",
            LastModifiedBy = "acceptance-test"
        });
        SeededSellableItemIds.Add(seededSellableItemId);

        string bundleName = $"Acceptance bundle {Guid.NewGuid()}";
        WebBundles.CreateBundleRequest validPayload = BuildValidCreateBundleRequest(componentReferenceId, bundleName);

        // When: the administrator creates a bundle through the real HTTP pipeline.
        WebBundles.CreateBundleResponse createdResponse =
            await PerformCallAndRetrieveContent<WebBundles.CreateBundleResponse>(
                () => Client.PutAsJsonAsync(AdminCreateBundleEndpoint, validPayload));

        // Then: the API returns the generated bundle identifier and it appears in the authorized catalog.
        Assert.That(createdResponse.Id, Is.Not.Null.And.Not.Empty, "Expected a non-empty created bundle id");
        CreatedBundleIds.Add(createdResponse.Id);

        List<WebBundles.BundleCatalogResponse> catalog =
            await PerformCallAndRetrieveContent<List<WebBundles.BundleCatalogResponse>>(
                () => Client.GetAsync(BundlesEndpoint));
        WebBundles.BundleCatalogResponse? createdBundle = catalog.FirstOrDefault(item => item.Id == createdResponse.Id);
        Assert.That(createdBundle, Is.Not.Null, "Expected created bundle to be listed in the authorized catalog");
        Assert.That(createdBundle!.Name, Is.EqualTo(bundleName));
        Assert.That(createdBundle.Description, Is.EqualTo(validPayload.Description));
        Assert.That(createdBundle.IsActive, Is.True);
        Assert.That(createdBundle.Prices, Is.Not.Empty);
        Assert.That(createdBundle.Components.Any(c => c.ReferenceId == componentReferenceId && c.Quantity == 1), Is.True);

        WebBundles.AdminGetBundlesResponse adminCatalog =
            await PerformCallAndRetrieveContent<WebBundles.AdminGetBundlesResponse>(
                () => Client.GetAsync(AdminCreateBundleEndpoint));
        WebBundles.BundleDTO? adminBundle =
            adminCatalog.Bundles.FirstOrDefault(item => item.Id == Guid.Parse(createdResponse.Id));
        Assert.That(adminBundle, Is.Not.Null, "Expected created bundle to be listed in the admin catalog");
        Assert.That(adminBundle!.Name, Is.EqualTo(bundleName));
        Assert.That(adminBundle.Description, Is.EqualTo(validPayload.Description));
        Assert.That(adminBundle.IsActive, Is.True);
        Assert.That(adminBundle.Components.Any(c => c.ReferenceId == componentReferenceId && c.Quantity == 1), Is.True);

        WebPricing.GetPriceDetailsResponse priceDetails =
            await PerformCallAndRetrieveContent<WebPricing.GetPriceDetailsResponse>(
                () => Client.GetAsync($"{AdminPricesEndpoint}/{createdResponse.Id}"));
        Assert.That(priceDetails.Product, Is.Not.Null);
        Assert.That(priceDetails.Product.ProductType, Is.EqualTo(WebPricing.ProductType.Bundle));
        Assert.That(priceDetails.Product.Prices, Is.Not.Empty);
    }

    [Test]
    [DisplayName("Should return unauthorized when deleting a bundle without authentication")]
    public async Task ShouldReturnUnauthorizedWhenDeletingBundleWithoutAuthentication()
    {
        RemoveAuthHeader();

        await PerformCallAndExpectStatusCode(
            () => Client.DeleteAsync($"{AdminCreateBundleEndpoint}/{Guid.NewGuid()}"),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    [DisplayName("Should return forbidden when a non-admin user tries to delete a bundle")]
    public async Task ShouldReturnForbiddenWhenNonAdminDeletesBundle()
    {
        await AuthenticateAsNewUser();

        await PerformCallAndExpectStatusCode(
            () => Client.DeleteAsync($"{AdminCreateBundleEndpoint}/{Guid.NewGuid()}"),
            HttpStatusCode.Forbidden);
    }

    [Test]
    [DisplayName("Should return not found when an administrator deletes a non-existent bundle")]
    public async Task ShouldReturnNotFoundWhenAdminDeletesMissingBundle()
    {
        await AuthenticateAsNewAdmin();

        await PerformCallAndExpectStatusCode(
            () => Client.DeleteAsync($"{AdminCreateBundleEndpoint}/{Guid.NewGuid()}"),
            HttpStatusCode.NotFound);
    }

    [Test]
    [DisplayName("Should delete an existing bundle when requested by an administrator")]
    public async Task ShouldDeleteExistingBundleWhenRequestedByAdmin()
    {
        await AuthenticateAsNewAdmin();
        string bundleId = Guid.NewGuid().ToString();
        IDynamoDBContext dynamoContext = GetObjectFromFactory<IDynamoDBContext>();
        await dynamoContext.SaveAsync(new BundleDBModel
        {
            BundleID = bundleId,
            Name = $"Delete acceptance bundle {bundleId}",
            Description = "Delete acceptance bundle description",
            IsActive = true,
            Created = DateTimeOffset.UtcNow,
            LastModified = DateTimeOffset.UtcNow,
            CreatedBy = "acceptance-test",
            LastModifiedBy = "acceptance-test",
            Items = []
        });
        CreatedBundleIds.Add(bundleId);

        await PerformCallAndExpectStatusCode(
            () => Client.DeleteAsync($"{AdminCreateBundleEndpoint}/{bundleId}"),
            HttpStatusCode.NoContent);

        await PerformCallAndExpectStatusCode(
            () => Client.DeleteAsync($"{AdminCreateBundleEndpoint}/{bundleId}"),
            HttpStatusCode.NotFound);

        WebBundles.AdminGetBundlesResponse adminCatalog =
            await PerformCallAndRetrieveContent<WebBundles.AdminGetBundlesResponse>(
                () => Client.GetAsync(AdminCreateBundleEndpoint));
        Assert.That(adminCatalog.Bundles.Any(item => item.Id == Guid.Parse(bundleId)), Is.False);
    }

    private static WebBundles.CreateBundleRequest BuildValidCreateBundleRequest(
        string referenceId,
        string? name = null,
        string? description = null) =>
        new()
        {
            Name = name ?? $"Acceptance bundle {Guid.NewGuid()}",
            Description = description ?? "Acceptance bundle description",
            Price = 10,
            Currency = "EUR",
            Components =
            [
                new WebBundles.CreateBundleComponentRequest
                {
                    ReferenceId = referenceId,
                    ProductType = WebBundles.CatalogProductType.DigitalRecording,
                    Quantity = 1
                }
            ]
        };
}
