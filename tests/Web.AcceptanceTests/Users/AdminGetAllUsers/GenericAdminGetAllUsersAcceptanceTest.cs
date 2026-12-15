using System.Net.Http;
using VibraHeka.Web.AcceptanceTests.Users;

namespace VibraHeka.Web.AcceptanceTests.Users.AdminGetAllUsers;

/// <summary>
/// Provides the route invocation for acceptance scenarios covering the administrative user selector.
/// </summary>
public abstract class GenericAdminGetAllUsersAcceptanceTest : GenericUserAcceptanceTest
{
    protected const string AdminGetAllUsersEndpoint = "/api/v1/users/admin/users";

    /// <summary>
    /// Sends a user-page request with an optional raw query string for pagination and binding scenarios.
    /// </summary>
    protected Task<HttpResponseMessage> InvokeAdminGetAllUsersEndpoint(string? queryString = null) =>
        Client.GetAsync($"{AdminGetAllUsersEndpoint}{queryString}");
}
