using System.Net;
using NUnit.Framework;
using VibraHeka.Web.Subscriptions;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

[TestFixture]
public class SubscribeTest : GenericSubscriptionAcceptanceTest
{
    [Test]
    public async Task ShouldReturnUnauthorizedWhenNotAuthenticated()
    {
        // Given
        RemoveAuthHeader();

        // When
        // Then
        await PerformCallAndExpectStatusCode(InvokeSubscribe, HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task ShouldCreateSubscriptionAndReturnCheckoutUrlWhenAuthenticated()
    {
        // Given
        await AuthenticateAsNewUser();

        // When
        SubscriptionResponse entity = await PerformSubscribe();

        // Then
        Assert.That(entity.Url.StartsWith("https://checkout.stripe.com/"), Is.True);
    }
}
