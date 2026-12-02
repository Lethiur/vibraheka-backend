using System.Net;
using System.Net.Http.Json;
using VibraHeka.Web.AcceptanceTests.Generic;
using VibraHeka.Web.Settings.Controllers;

namespace VibraHeka.Web.AcceptanceTests.Settings;

public abstract class GenericSettingsTest : GenericAcceptanceTest<VibraHekaProgram>
{
    protected const string AdminSettingsEndpoint = "/api/v1/settings/admin";

    protected Task<HttpResponseMessage> InvokeUpdateAdminSettings(UpdateTemplateForActionRequest request) =>
        Client.PatchAsJsonAsync(AdminSettingsEndpoint, request);

    protected Task<HttpResponseMessage> InvokeGetAdminSettings() =>
        Client.GetAsync(AdminSettingsEndpoint);

    protected Task PerformUpdateAdminSettings(UpdateTemplateForActionRequest request) =>
        PerformCallAndExpectStatusCode(
            () => InvokeUpdateAdminSettings(request),
            HttpStatusCode.NoContent);

    protected Task<GetTemplateResponse> PerformGetAdminSettings() =>
        PerformCallAndRetrieveContent<GetTemplateResponse>(InvokeGetAdminSettings);
}
