using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace VibraHeka.Web.AcceptanceTests.Generic;

/// <summary>
/// Gives ordinary acceptance tests an isolated limiter key while preserving explicit
/// client IPs used by the dedicated rate-limit tests.
/// </summary>
public sealed class IsolatedClientIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return application =>
        {
            application.Use(async (context, nextMiddleware) =>
            {
                string? testIp = context.Request.Headers["X-Test-Isolated-IP"].FirstOrDefault();
                if (IPAddress.TryParse(testIp, out IPAddress? address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                await nextMiddleware();
            });
            next(application);
        };
    }
}
