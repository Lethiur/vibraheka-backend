using System.Net.Http;
using VibraHeka.Web.AcceptanceTests.Subscription;

namespace VibraHeka.Web.AcceptanceTests.Subscription.AdminGetUserSubscription;

/// <summary>
/// Provides the GET route invocation for administrative subscription lookup acceptance cases.
/// </summary>
public abstract class GenericAdminGetUserSubscriptionAcceptanceTest : GenericSubscriptionAcceptanceTest
{
    protected Task<HttpResponseMessage> InvokeAdminGetUserSubscription(string userId) =>
        Client.GetAsync($"{AdminUserSubscriptionEndpoint}/{userId}/subscription");
}
