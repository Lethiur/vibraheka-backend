using System.ComponentModel;
using System.Net;
using System.Text;
using CSharpFunctionalExtensions;
using Infrastructure.Rest.Client.Stripe.Errors;
using Infrastructure.Rest.Client.Stripe.Models;
using MediatR;
using NUnit.Framework;
using VibraHeka.Domain.Catalog.Errors;

namespace VibraHeka.Infrastructure.Rest.Client.UnitTests.Stripe.CatalogAdapterTest;

[TestFixture]
[NUnit.Framework.Category("Unit")]
public sealed class UpdateProductInGatewayAsyncTest : GenericCatalogAdapterTest
{
    [Test]
    [DisplayName("Should return Success when Stripe product update succeeds")]
    public async Task ShouldReturnSuccessWhenStripeProductUpdateSucceeds()
    {
        FakeHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(BuildStripeProductSuccessJson("prod_update_1"), Encoding.UTF8, "application/json")
        });

        Result<Unit> result = await Adapter.UpdateProductInGatewayAsync(
            "prod_update_1",
            "Updated Name",
            "Updated Description",
            CancellationToken.None);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(FakeHandler.RequestCount, Is.EqualTo(1));
        Assert.That(FakeHandler.CapturedRequests[0].RequestUri!.AbsolutePath, Does.Contain("/v1/products/prod_update_1"));
    }

    [Test]
    [DisplayName("Should map Stripe S-004 failure to CAT-016")]
    public async Task ShouldMapStripeUpdateFailureToCatalogError()
    {
        FakeHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(BuildStripeErrorJson(), Encoding.UTF8, "application/json")
        });

        Result<Unit> result = await Adapter.UpdateProductInGatewayAsync(
            "prod_update_1",
            "Updated Name",
            "Updated Description",
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(CatalogErrors.FailedToUpdateProduct),
            $"Expected '{CatalogErrors.FailedToUpdateProduct}' after mapping Stripe S-004, but got '{result.Error}'");
    }

    [Test]
    [DisplayName("Should return Stripe S-004 when direct product update fails")]
    public async Task ShouldReturnStripeUpdateFailureFromDirectClient()
    {
        FakeHandler.EnqueueResponse(new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent(BuildStripeErrorJson(), Encoding.UTF8, "application/json")
        });

        Result<Unit> result = await StripeClient.UpdateProductAsync(
            new UpdateProductRequest
            {
                ExternalProductId = "prod_update_1",
                Name = "Updated Name",
                Description = "Updated Description"
            },
            CancellationToken.None);

        Assert.That(result.IsFailure, Is.True);
        Assert.That(result.Error, Is.EqualTo(StripeErrors.FailedToUpdateProduct),
            $"Expected '{StripeErrors.FailedToUpdateProduct}' from StripeAPIClient, but got '{result.Error}'");
    }
}
