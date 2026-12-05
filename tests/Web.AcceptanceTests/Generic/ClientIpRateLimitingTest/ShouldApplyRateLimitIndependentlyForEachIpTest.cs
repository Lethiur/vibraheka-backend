using System.Net;
using NUnit.Framework;

namespace VibraHeka.Web.AcceptanceTests.Generic.ClientIpRateLimitingTest;

[TestFixture]
public class ShouldApplyRateLimitIndependentlyForEachIpTest : GenericClientIpRateLimitingTest
{
    [Test]
    public async Task ShouldApplyRateLimitIndependentlyForEachIp()
    {
        // Given
        const string firstClientIp = "192.0.2.20";
        const string secondClientIp = "192.0.2.21";

        // When
        for (int requestNumber = 1; requestNumber <= 10; requestNumber++)
        {
            using HttpResponseMessage response = await SendRequestAsync(firstClientIp);
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.TooManyRequests),
                $"Expected request {requestNumber} for the first IP to be accepted but got {response.StatusCode}");
        }

        using HttpResponseMessage rejectedResponse = await SendRequestAsync(firstClientIp);
        using HttpResponseMessage secondIpResponse = await SendRequestAsync(secondClientIp);

        // Then
        Assert.That(rejectedResponse.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests),
            $"Expected the exhausted first IP to be rejected but got {rejectedResponse.StatusCode}");
        Assert.That(secondIpResponse.StatusCode, Is.Not.EqualTo(HttpStatusCode.TooManyRequests),
            $"Expected the second IP to have an independent limit but got {secondIpResponse.StatusCode}");
    }
}
