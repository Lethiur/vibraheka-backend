using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace VibraHeka.Web.AcceptanceTests.Generic.ClientIpRateLimitingTest;

public class ClientIpOverrideStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return application =>
        {
            application.Use(async (context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress =
                    IPAddress.Parse(context.Request.Headers["X-Test-Client-IP"].ToString());
                await nextMiddleware();
            });
            next(application);
        };
    }
}
