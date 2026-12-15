using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using NUnit.Framework;
using VibraHeka.Domain.Common.Interfaces;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Users.Errors;
using VibraHeka.Web.Controllers.Users;
using VibraHeka.Web.Users;
using DisplayNameAttribute = System.ComponentModel.DisplayNameAttribute;

namespace VibraHeka.Web.AcceptanceTests.Users.AdminGetAllUsers;

/// <summary>
/// Exercises the admin user selector endpoint through authentication, persistence, and JSON serialization.
/// </summary>
[TestFixture]
[Category("Acceptance")]
public sealed class AdminGetAllUsersTest : GenericAdminGetAllUsersAcceptanceTest
{
    [Test]
    [DisplayName("Should return paged minimal user details")]
    public async Task ShouldReturnMinimalUserDetails()
    {
        // Given: persisted user, administrator, and therapist records with distinct roles.
        await AuthenticateAsNewUser();
        Guid userId = GetuserID();
        UserEntity expectedUser = await CheckForUser(userId.ToString());

        await AuthenticateAsNewAdmin();
        Guid adminId = GetuserID();
        UserEntity expectedAdmin = await CheckForUser(adminId.ToString());

        CreateTherapistRequest therapistRequest = ValidCreateTherapistRequest(
            email: TheFaker.Internet.Email(),
            firstName: "SelectorFirst",
            middleName: "SelectorMiddle",
            lastName: "SelectorLast");
        CreateTherapistResponse therapistResponse = await PerformCreateTherapist(therapistRequest);
        UserEntity expectedTherapist = await CheckForUser(therapistResponse.Id.ToString());
        List<UserEntity> expectedUsers = [expectedUser, expectedAdmin, expectedTherapist];

        // When: the administrator follows opaque cursors until the seeded users are found or the scan ends.
        Dictionary<string, UserEntity> expectedUsersById = expectedUsers.ToDictionary(
            expected => expected.Id,
            StringComparer.Ordinal);
        Dictionary<string, JsonElement> actualUsersById = new(StringComparer.Ordinal);
        HashSet<string> seenContinuationTokens = new(StringComparer.Ordinal);
        string? continuationToken = null;
        bool scanHasMorePages = true;

        while (actualUsersById.Count < expectedUsersById.Count && scanHasMorePages)
        {
            string query = continuationToken is null
                ? "?limit=100"
                : $"?limit=100&continuationToken={Uri.EscapeDataString(continuationToken)}";
            HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint(query);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK),
                $"Expected HTTP {(int)HttpStatusCode.OK} but got {(int)response.StatusCode}");
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            JsonElement page = document.RootElement;
            string[] expectedEnvelopeNames = ["items", "continuationToken"];
            string[] actualEnvelopeNames = page.EnumerateObject()
                .Select(property => property.Name)
                .ToArray();
            Assert.That(actualEnvelopeNames, Is.EquivalentTo(expectedEnvelopeNames),
                $"Expected only page envelope properties but got '{string.Join(", ", actualEnvelopeNames)}'");
            JsonElement users = page.GetProperty("items");
            Assert.That(users.ValueKind, Is.EqualTo(JsonValueKind.Array),
                $"Expected page items to be a JSON array but got {users.ValueKind}");
            Assert.That(users.GetArrayLength(), Is.LessThanOrEqualTo(100),
                $"Expected no more than 100 users in the page but got {users.GetArrayLength()}");

            foreach (JsonElement user in users.EnumerateArray())
            {
                string? returnedUserId = user.GetProperty("id").GetString();
                if (returnedUserId is not null && expectedUsersById.ContainsKey(returnedUserId))
                {
                    actualUsersById.TryAdd(returnedUserId, user.Clone());
                }
            }

            JsonElement nextTokenElement = page.GetProperty("continuationToken");
            Assert.That(
                nextTokenElement.ValueKind is JsonValueKind.String or JsonValueKind.Null,
                Is.True,
                $"Expected continuationToken to be a string or null but got {nextTokenElement.ValueKind}");
            if (nextTokenElement.ValueKind == JsonValueKind.Null)
            {
                scanHasMorePages = false;
            }
            else
            {
                string nextToken = nextTokenElement.GetString() ?? string.Empty;
                bool cursorIsNew = seenContinuationTokens.Add(nextToken);
                Assert.That(cursorIsNew, Is.True,
                    $"Expected a new continuation cursor, but cursor '{nextToken}' was repeated");
                continuationToken = nextToken;
            }
        }

        // Then: each seeded record is present with the documented selector fields including nullable subscriptionStatus.
        string[] foundUserIds = actualUsersById.Keys.ToArray();
        Assert.That(actualUsersById.Count, Is.EqualTo(expectedUsersById.Count),
            $"Expected to find seeded users '{string.Join(", ", expectedUsersById.Keys)}' but found '{string.Join(", ", foundUserIds)}'");

        string[] expectedPropertyNames = ["id", "firstName", "lastName", "email", "subscriptionStatus"];
        foreach (UserEntity expected in expectedUsers)
        {
            JsonElement actual = actualUsersById[expected.Id];
            string[] actualPropertyNames = actual.EnumerateObject()
                .Select(property => property.Name)
                .ToArray();

            Assert.That(actualPropertyNames, Is.EquivalentTo(expectedPropertyNames),
                $"Expected only selector properties for user '{expected.Id}' but got '{string.Join(", ", actualPropertyNames)}'");
            Assert.That(actual.GetProperty("id").GetString(), Is.EqualTo(expected.Id),
                $"Expected id '{expected.Id}' but got '{actual.GetProperty("id").GetString()}'");
            Assert.That(actual.GetProperty("email").GetString(), Is.EqualTo(expected.Email),
                $"Expected email '{expected.Email}' but got '{actual.GetProperty("email").GetString()}'");
            Assert.That(actual.GetProperty("firstName").GetString(), Is.EqualTo(expected.FirstName),
                $"Expected first name '{expected.FirstName}' but got '{actual.GetProperty("firstName").GetString()}'");
            Assert.That(actual.GetProperty("lastName").GetString(), Is.EqualTo(expected.LastName),
                $"Expected last name '{expected.LastName}' but got '{actual.GetProperty("lastName").GetString()}'");
            Assert.That(actual.GetProperty("subscriptionStatus").ValueKind, Is.EqualTo(JsonValueKind.Null),
                $"Expected null subscriptionStatus for user '{expected.Id}' without a subscription");
        }
    }

    [Test]
    [DisplayName("Should continue to a distinct user page with a protected cursor")]
    public async Task ShouldContinueToNextPageWithProtectedCursor()
    {
        // Given: a regular user and an administrator have both been persisted for this scan.
        await AuthenticateAsNewUser();
        string regularUserId = GetuserID().ToString();
        await AuthenticateAsNewAdmin();
        string adminUserId = GetuserID().ToString();

        // When: the administrator requests one item and then follows the returned cursor.
        HttpResponseMessage firstResponse = await InvokeAdminGetAllUsersEndpoint("?limit=1");

        // Then: the first bounded page carries an opaque continuation token.
        Assert.That(firstResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            $"Expected HTTP {(int)HttpStatusCode.OK} but got {(int)firstResponse.StatusCode}");
        using JsonDocument firstDocument = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        JsonElement firstPage = firstDocument.RootElement;
        JsonElement firstItems = firstPage.GetProperty("items");
        Assert.That(firstItems.GetArrayLength(), Is.EqualTo(1),
            $"Expected one item in the requested page but got {firstItems.GetArrayLength()}");
        string? firstUserId = firstItems[0].GetProperty("id").GetString();
        JsonElement tokenElement = firstPage.GetProperty("continuationToken");
        Assert.That(tokenElement.ValueKind, Is.EqualTo(JsonValueKind.String),
            $"Expected a protected cursor string but got {tokenElement.ValueKind}");
        string continuationToken = tokenElement.GetString() ?? string.Empty;
        Assert.That(continuationToken, Does.Not.Contain(regularUserId),
            $"Expected protected cursor not to expose user key '{regularUserId}'");
        Assert.That(continuationToken, Does.Not.Contain(adminUserId),
            $"Expected protected cursor not to expose user key '{adminUserId}'");

        HttpResponseMessage secondResponse = await InvokeAdminGetAllUsersEndpoint(
            $"?limit=1&continuationToken={Uri.EscapeDataString(continuationToken)}");
        Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            $"Expected HTTP {(int)HttpStatusCode.OK} but got {(int)secondResponse.StatusCode}");
        using JsonDocument secondDocument = JsonDocument.Parse(await secondResponse.Content.ReadAsStringAsync());
        JsonElement secondItems = secondDocument.RootElement.GetProperty("items");
        Assert.That(secondItems.GetArrayLength(), Is.EqualTo(1),
            $"Expected one item on the next page but got {secondItems.GetArrayLength()}");
        string? secondUserId = secondItems[0].GetProperty("id").GetString();
        Assert.That(secondUserId, Is.Not.EqualTo(firstUserId),
            $"Expected the continuation page to differ from '{firstUserId}' but got '{secondUserId}'");
    }

    [Test]
    [DisplayName("Should limit the default page to fifty users")]
    public async Task ShouldUseDefaultPageLimitOfFifty()
    {
        // Given: an authenticated administrator requests the endpoint without an explicit limit.
        await AuthenticateAsNewAdmin();

        // When: the administrator requests the default page.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint();

        // Then: the default request succeeds and returns no more than the default page size.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            $"Expected HTTP {(int)HttpStatusCode.OK} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        int actualItemCount = document.RootElement.GetProperty("items").GetArrayLength();
        Assert.That(actualItemCount, Is.LessThanOrEqualTo(50),
            $"Expected the default page to contain at most 50 users but got {actualItemCount}");
    }

    [Test]
    [DisplayName("Should reject a structurally invalid protected cursor")]
    public async Task ShouldRejectStructurallyInvalidProtectedCursor()
    {
        // Given: an administrator and a valid protected token containing the wrong cursor key shape.
        await AuthenticateAsNewAdmin();
        UserContinuationTokenProtector tokenProtector =
            GetObjectFromFactory<UserContinuationTokenProtector>();
        string invalidProtectedCursor = tokenProtector.Protect("{\"UnexpectedKey\":\"not-a-user-key\"}");

        // When: the administrator submits that protected but structurally invalid cursor.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint(
            $"?continuationToken={Uri.EscapeDataString(invalidProtectedCursor)}");

        // Then: the controller rejects the cursor before the paged query can reach DynamoDB.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"Expected HTTP {(int)HttpStatusCode.BadRequest} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string? actualError = document.RootElement.GetProperty("errorCode").GetString();
        Assert.That(actualError, Is.EqualTo(UserErrors.InvalidContinuationToken),
            $"Expected invalid-cursor code '{UserErrors.InvalidContinuationToken}' but got '{actualError}'");
    }

    [Test]
    [DisplayName("Should reject a malformed opaque continuation token")]
    public async Task ShouldRejectMalformedOpaqueContinuationToken()
    {
        // Given: an administrator and a token that was not produced by the API.
        await AuthenticateAsNewAdmin();

        // When: the administrator submits the malformed opaque token.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint(
            "?continuationToken=not-a-protected-token");

        // Then: token verification fails with a bad-request response and the stable error code.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"Expected HTTP {(int)HttpStatusCode.BadRequest} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string? actualError = document.RootElement.GetProperty("errorCode").GetString();
        Assert.That(actualError, Is.EqualTo(UserErrors.InvalidContinuationToken),
            $"Expected invalid-cursor code '{UserErrors.InvalidContinuationToken}' but got '{actualError}'");
    }

    [Test]
    [DisplayName("Should return a distinguishable error for a cursor from another key ring")]
    public async Task ShouldRejectCursorFromDifferentKeyRing()
    {
        // Given: an administrator and a cursor encrypted with a different Data Protection key ring.
        await AuthenticateAsNewAdmin();
        UserContinuationTokenProtector otherInstanceProtector = new(
            new EphemeralDataProtectionProvider(),
            GetObjectFromFactory<ICurrentUserService>());
        string cursorFromOtherKeyRing = otherInstanceProtector.Protect("{\"Id\":\"opaque-user-key\"}");

        // When: the administrator submits the cursor to this application instance.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint(
            $"?continuationToken={Uri.EscapeDataString(cursorFromOtherKeyRing)}");

        // Then: the API returns only the stable invalid-cursor code without echoing the cursor.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"Expected HTTP {(int)HttpStatusCode.BadRequest} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string[] actualResponseProperties = document.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .ToArray();
        Assert.That(actualResponseProperties, Is.EqualTo(new[] { "errorCode" }),
            $"Expected only errorCode in the response but got {string.Join(", ", actualResponseProperties)}");
        string? actualError = document.RootElement.GetProperty("errorCode").GetString();
        Assert.That(actualError, Is.EqualTo(UserErrors.InvalidContinuationToken),
            $"Expected invalid-cursor code '{UserErrors.InvalidContinuationToken}' but got '{actualError}'");
    }

    [TestCase(0)]
    [TestCase(101)]
    [DisplayName("Should reject numeric page limits outside the supported bounds")]
    public async Task ShouldRejectNumericLimitOutsideBounds(int limit)
    {
        // Given: an authenticated administrator and a numeric limit outside 1 through 100.
        await AuthenticateAsNewAdmin();

        // When: the administrator requests a page using the invalid numeric limit.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint($"?limit={limit}");

        // Then: the API returns an explicit bad request.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"Expected HTTP {(int)HttpStatusCode.BadRequest} for limit {limit} but got {(int)response.StatusCode}");
    }

    [Test]
    [DisplayName("Should reject a nonnumeric page limit during query binding")]
    public async Task ShouldRejectNonnumericLimit()
    {
        // Given: an authenticated administrator and a nonnumeric limit query value.
        await AuthenticateAsNewAdmin();

        // When: the request model binder attempts to parse the page limit.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint("?limit=abc");

        // Then: malformed query binding is rejected as a bad request with US-019, not treated as a default limit.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"Expected HTTP {(int)HttpStatusCode.BadRequest} but got {(int)response.StatusCode}");
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string? actualError = document.RootElement.GetProperty("errorCode").GetString();
        Assert.That(actualError, Is.EqualTo(UserErrors.InvalidAdminUserLimit),
            $"Expected invalid-limit code '{UserErrors.InvalidAdminUserLimit}' but got '{actualError}'");
    }

    [Test]
    [DisplayName("Should forbid a non-administrator from listing all users")]
    public async Task ShouldForbidNonAdministrator()
    {
        // Given: an authenticated user without administrator privileges.
        await AuthenticateAsNewUser();

        // When: the user requests the administrator-only selector endpoint.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint();

        // Then: the existing authorization pipeline rejects the request.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            $"Expected HTTP {(int)HttpStatusCode.Forbidden} but got {(int)response.StatusCode}");
    }

    [Test]
    [DisplayName("Should forbid a non-administrator even when limit or continuation token is malformed")]
    public async Task ShouldForbidNonAdministratorWithInvalidInputs()
    {
        // Given: an authenticated user without administrator privileges submitting invalid query parameters.
        await AuthenticateAsNewUser();

        // When: the user requests the endpoint with a nonnumeric limit and a tampered continuation token.
        HttpResponseMessage response = await InvokeAdminGetAllUsersEndpoint(
            "?limit=abc&continuationToken=tampered-token");

        // Then: admin authorization runs before binding/token validation and rejects with 403 Forbidden.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            $"Expected HTTP {(int)HttpStatusCode.Forbidden} but got {(int)response.StatusCode}");
    }
}
