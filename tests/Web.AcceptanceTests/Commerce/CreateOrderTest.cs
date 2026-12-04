using System.Net;
using NUnit.Framework;
using VibraHeka.Domain.Commerce.Errors;
using VibraHeka.Web.Catalog.Orders.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Commerce;

[TestFixture]
public class CreateOrderTest : GenericOrdersTest
{
    [Test]
    public async Task ShouldReturn401WhenNoAuthenticationToken()
    {
        // Given: no authentication token is set on the client
        RemoveAuthHeader();

        // When: calling the orders endpoint without a bearer token
        // Then: the response should be 401 Unauthorized
        await PerformCallAndExpectStatusCode(
            () => InvokeCreateOrderEndpoint(BuildValidRequest(Guid.NewGuid())),
            HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldReturn400WhenOrderLinesIsEmpty()
    {
        // Given: an authenticated user
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with empty order lines
        // Then: the response should be 400 Bad Request
        await PerformCallAndExpectError(
            () => InvokeCreateOrderEndpoint(BuildRequestWithNoLines(Guid.NewGuid())),
            CommerceErrors.InvalidOrderLines);
    }

    [Test]
    public async Task ShouldReturn400WhenIdempotencyKeyIsEmpty()
    {
        // Given: an authenticated user
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with an empty IdempotencyKey
        // Then: the response should be 400 Bad Request (validator rejects)
        await PerformCallAndExpectError(
            () => InvokeCreateOrderEndpoint(BuildRequestWithEmptyIdempotencyKey()),
            CommerceErrors.InvalidOrder);
    }

    [Test]
    public async Task ShouldReturn400WhenSellableItemIdIsEmptyInALine()
    {
        // Given: an authenticated user
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with an empty SellableItemID in a line
        // Then: the response should be 400 Bad Request (validator rejects)
        await PerformCallAndExpectError(
            () => InvokeCreateOrderEndpoint(BuildRequestWithEmptySellableItemId()),
            CommerceErrors.InvalidOrderLines);
    }

    [Test]
    public async Task ShouldReturn400WhenSellableItemPriceIdIsEmptyInALine()
    {
        // Given: an authenticated user
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with an empty SellableItemPriceID in a line
        // Then: the response should be 400 Bad Request (validator rejects)
        await PerformCallAndExpectError(
            () => InvokeCreateOrderEndpoint(BuildRequestWithEmptySellableItemPriceId()),
            CommerceErrors.InvalidOrderLines);
    }

    [Test]
    public async Task ShouldReturn400WhenQuantityIsZeroInALine()
    {
        // Given: an authenticated user
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with Quantity=0 in a line
        // Then: the response should be 400 Bad Request (validator rejects)
        await PerformCallAndExpectError(
            () => InvokeCreateOrderEndpoint(BuildRequestWithZeroQuantity()),
            CommerceErrors.InvalidOrderLines);
    }

    [Test]
    public async Task ShouldReturn201WithCreateOrderResponseWhenRequestIsValid()
    {
        // Given: a catalog product is seeded via the catalog endpoint before placing the order
        (Guid sellableItemId, Guid sellableItemPriceId) = await SeedCatalogProductAsync();

        // And: an authenticated user with JWT
        await AuthenticateAsNewUser();

        // When: calling the orders endpoint with a valid request using the seeded IDs
        // Then: the response should be 200 OK with CreateOrderResponse content
        CreateOrderResponse entity = await PerformCreateOrderEndpoint(
            BuildValidRequest(sellableItemId, sellableItemPriceId, Guid.NewGuid()));

        Assert.That(entity, Is.Not.Null,
            "Expected CreateOrderResponse in content but got null");
        Assert.That(entity.CheckoutUrl, Is.Not.Null,
            $"Expected a non-empty CheckoutURL but got: '{entity.CheckoutUrl}'");
    }
}
