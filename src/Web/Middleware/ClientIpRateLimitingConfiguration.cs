using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using VibraHeka.Application.Common.Exceptions;
using VibraHeka.Web.Catalog.Recordings.Controllers;

namespace VibraHeka.Web.Middleware;

public class ClientIpRateLimitingConfiguration
{
    public void AddClientIpRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (rejectionContext, cancellationToken) =>
            {
                await rejectionContext.HttpContext.Response.WriteAsJsonAsync(
                    new BadRequestResponse { ErrorCode = AppErrors.RateLimitExceeded },
                    cancellationToken);
            };
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = 10,
                        QueueLimit = 0,
                        Window = TimeSpan.FromSeconds(1)
                    }));
        });
    }

    public void UseClientIpRateLimiting(IApplicationBuilder app)
    {
        app.UseRateLimiter();
    }
}
