using System.Net;
using NUnit.Framework;

namespace VibraHeka.Web.AcceptanceTests.Generic.ClientIpRateLimitingTest;

[TestFixture]
public class ShouldIgnoreXForwardedForWhenApplyingRateLimitTest : GenericClientIpRateLimitingTest
{
    [Test]
    public async Task ShouldIgnoreXForwardedForWhenApplyingRateLimit()
    {
        // Given
        const string clientIp = "192.0.2.30";

        // When
        for (int requestNumber = 1; requestNumber <= 10; requestNumber++)
        {
            using HttpResponseMessage response = await SendRequestAsync(
                clientIp,
                $"198.51.100.{requestNumber}");
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.TooManyRequests),
                $"Expected request {requestNumber} to be accepted but got {response.StatusCode}");
        }

        using HttpResponseMessage rejectedResponse = await SendRequestAsync(
            clientIp,
            "203.0.113.11");

        // Then
        Assert.That(rejectedResponse.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests),
            $"Expected spoofed X-Forwarded-For to not bypass the limit but got {rejectedResponse.StatusCode}");
    }
}
