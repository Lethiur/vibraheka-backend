namespace VibraHeka.Web.AcceptanceTests.Generic.ClientIpRateLimitingTest;

public abstract class GenericClientIpRateLimitingTest : GenericAcceptanceTest<VibraHeka.Web.VibraHekaProgram>
{
    protected GenericClientIpRateLimitingTest()
        : base(new ClientIpOverrideStartupFilter())
    {
    }

    protected async Task<HttpResponseMessage> SendRequestAsync(
        string clientIp,
        string? forwardedFor = null)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/");
        request.Headers.Add("X-Test-Client-IP", clientIp);

        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        return await Client.SendAsync(request);
    }
}
