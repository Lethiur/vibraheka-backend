using System.Net;
using System.Text;
using CSharpFunctionalExtensions;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces.Subscription;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Subscriptions.Errors;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;
using DomainOrderStatus = VibraHeka.Domain.Commerce.Enums.OrderStatus;
using DomainSubscriptionStatus = VibraHeka.Domain.Common.Enums.SubscriptionStatus;

namespace VibraHeka.Web.AcceptanceTests.Subscription;

/// <summary>
/// Verifies the administrative subscription PATCH endpoint through the running API.
/// </summary>
[TestFixture]
[Category("Acceptance")]
public sealed class AdminUpdateUserSubscriptionTest : GenericSubscriptionAcceptanceTest
{
    private string? SubscriptionTargetUserId;

    [TearDown]
    public async Task CleanupSubscriptionRecord()
    {
        // Remove the subscription seeded by the persistence acceptance case after assertions complete.
        if (SubscriptionTargetUserId is null)
        {
            return;
        }

        ISubscriptionRepository subscriptionRepository = GetObjectFromFactory<ISubscriptionRepository>();
        Result<SubscriptionEntity> subscription =
            await subscriptionRepository.GetSubscriptionDetailsForUser(
                SubscriptionTargetUserId,
                CancellationToken.None);
        if (subscription.IsSuccess)
        {
            await subscriptionRepository.DeleteSubscriptionForUser(subscription.Value, CancellationToken.None);
        }

        SubscriptionTargetUserId = null;
    }

    [Test]
    [DisplayName("Should update the supplied end date and preserve omitted subscription fields")]
    public async Task ShouldUpdateEndDateAndPreserveOmittedFields()
    {
        // Given: a target user with an existing subscription and an authenticated administrator.
        await AuthenticateAsNewUser();
        string targetUserId = GetuserID().ToString();
        SubscriptionTargetUserId = targetUserId;
        Result<SubscriptionEntity> seededSubscription = await SeedSubscription(
            targetUserId,
            DomainSubscriptionStatus.Active,
            DomainOrderStatus.PendingPayment);
        Assert.That(seededSubscription.IsSuccess, Is.True,
            $"Expected the test subscription to be seeded but got '{(seededSubscription.IsFailure ? seededSubscription.Error : "N/A")}'");

        await AuthenticateAsNewAdmin();
        DateTimeOffset requestedEndDate = new(2031, 4, 15, 0, 0, 0, TimeSpan.Zero);

        // When: the administrator patches only the subscription end date.
        await PerformCallAndExpectStatusCode(
            () => InvokeAdminUpdateUserSubscription(targetUserId, new { endDate = requestedEndDate }),
            HttpStatusCode.NoContent);

        // Then: the existing DynamoDB record has the requested date and unchanged status values.
        ISubscriptionRepository subscriptionRepository = GetObjectFromFactory<ISubscriptionRepository>();
        Result<SubscriptionEntity> persistedSubscription =
            await subscriptionRepository.GetSubscriptionDetailsForUser(targetUserId, CancellationToken.None);
        Assert.That(persistedSubscription.IsSuccess, Is.True,
            $"Expected the subscription to remain available but got '{(persistedSubscription.IsFailure ? persistedSubscription.Error : "N/A")}'");
        Assert.That(persistedSubscription.Value.EndDate, Is.EqualTo(requestedEndDate),
            $"Expected end date {requestedEndDate} but got {persistedSubscription.Value.EndDate}");
        Assert.That(persistedSubscription.Value.SubscriptionStatus, Is.EqualTo(DomainSubscriptionStatus.Active),
            $"Expected subscription status to remain {DomainSubscriptionStatus.Active} but got {persistedSubscription.Value.SubscriptionStatus}");
        Assert.That(persistedSubscription.Value.Status, Is.EqualTo(DomainOrderStatus.PendingPayment),
            $"Expected order status to remain {DomainOrderStatus.PendingPayment} but got {persistedSubscription.Value.Status}");
    }

    [Test]
    [DisplayName("Should reject a patch with no supplied fields")]
    public async Task ShouldReturnBadRequestForEmptyPatch()
    {
        // Given: an administrator and a valid target identifier, but an empty patch payload.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the API receives a request that does not ask to change any field.
        await PerformCallAndExpectError(
            () => InvokeAdminUpdateUserSubscription(targetUserId, new { }),
            SubscriptionErrors.InvalidAdminSubscriptionUpdate);
        // Then: the API returns the domain validation error for an empty patch.
    }

    [Test]
    [DisplayName("Should reject a default end date at the API boundary")]
    public async Task ShouldReturnBadRequestForInvalidEndDate()
    {
        // Given: an administrator and a patch containing the invalid default date.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the API validates the supplied date.
        await PerformCallAndExpectError(
            () => InvokeAdminUpdateUserSubscription(
                targetUserId,
                new { endDate = DateTimeOffset.MinValue }),
            SubscriptionErrors.InvalidAdminSubscriptionUpdate);
        // Then: the API returns the domain validation error for the invalid date.
    }

    [Test]
    [DisplayName("Should reject an undefined subscription status at the API boundary")]
    public async Task ShouldReturnBadRequestForInvalidSubscriptionStatus()
    {
        // Given: an administrator and a valid date paired with an undefined status.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the API validates the status value.
        await PerformCallAndExpectError(
            () => InvokeAdminUpdateUserSubscription(
                targetUserId,
                new
                {
                    endDate = DateTimeOffset.UtcNow.AddDays(30),
                    subscriptionStatus = 999
                }),
            SubscriptionErrors.InvalidAdminSubscriptionUpdate);
        // Then: the API returns the domain validation error for the undefined subscription status.
    }

    [Test]
    [DisplayName("Should reject an undefined order status at the API boundary")]
    public async Task ShouldReturnBadRequestForInvalidOrderStatus()
    {
        // Given: an administrator and a valid date paired with an undefined order status.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the API validates the order status value.
        await PerformCallAndExpectError(
            () => InvokeAdminUpdateUserSubscription(
                targetUserId,
                new
                {
                    endDate = DateTimeOffset.UtcNow.AddDays(30),
                    orderStatus = 999
                }),
            SubscriptionErrors.InvalidAdminSubscriptionUpdate);
        // Then: the API returns the domain validation error for the undefined order status.
    }

    [Test]
    [DisplayName("Should return not found when the target has no subscription")]
    public async Task ShouldReturnNotFoundWhenSubscriptionIsMissing()
    {
        // Given: an administrator and a user identifier without a subscription record.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the administrator sends a valid update for the user.
        await PerformCallAndExpectStatusCode(
            () => InvokeAdminUpdateUserSubscription(
                targetUserId,
                new { endDate = DateTimeOffset.UtcNow.AddDays(30) }),
            HttpStatusCode.NotFound);
        // Then: the endpoint maps the missing subscription result to HTTP 404.
    }

    [Test]
    [DisplayName("Should forbid a non-administrator from updating a subscription")]
    public async Task ShouldForbidNonAdministrator()
    {
        // Given: a signed-in regular user and a syntactically valid update request.
        await AuthenticateAsNewUser();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the user sends the admin-only request.
        await PerformCallAndExpectStatusCode(
            () => InvokeAdminUpdateUserSubscription(
                targetUserId,
                new { endDate = DateTimeOffset.UtcNow.AddDays(30) }),
            HttpStatusCode.Forbidden);
        // Then: the request is denied before any subscription lookup is needed.
    }

    [Test]
    [DisplayName("Should reject a null JSON body with coded validation error for an administrator")]
    public async Task ShouldReturnBadRequestForNullBody()
    {
        // Given: an authenticated administrator sending a JSON null payload.
        await AuthenticateAsNewAdmin();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the endpoint receives a null body.
        await PerformCallAndExpectError(
            () => Client.PatchAsync(
                $"{AdminUserSubscriptionEndpoint}/{targetUserId}/subscription",
                new StringContent("null", Encoding.UTF8, "application/json")),
            SubscriptionErrors.InvalidAdminSubscriptionUpdate);
    }

    [Test]
    [DisplayName("Should forbid a non-administrator even when the JSON body is null")]
    public async Task ShouldForbidNonAdministratorWithNullBody()
    {
        // Given: a regular user sending a JSON null payload to the admin subscription endpoint.
        await AuthenticateAsNewUser();
        string targetUserId = Guid.NewGuid().ToString();

        // When: the user sends the request.
        await PerformCallAndExpectStatusCode(
            () => Client.PatchAsync(
                $"{AdminUserSubscriptionEndpoint}/{targetUserId}/subscription",
                new StringContent("null", Encoding.UTF8, "application/json")),
            HttpStatusCode.Forbidden);
    }
}
