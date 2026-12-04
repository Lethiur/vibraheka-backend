using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace VibraHeka.Web.Filters;

/// <summary>
/// Global action filter that logs incoming controller requests with sanitized parameters
/// and outgoing responses with execution duration and error context.
/// </summary>
public class ControllerLoggingActionFilter(ILogger<ControllerLoggingActionFilter> logger) : IAsyncActionFilter
{
    /// <inheritdoc />
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        string controllerName = context.ActionDescriptor is ControllerActionDescriptor controllerDescriptor
            ? controllerDescriptor.ControllerName
            : context.RouteData.Values["controller"]?.ToString() ?? context.Controller.GetType().Name;

        string actionName = context.ActionDescriptor is ControllerActionDescriptor actionDescriptor
            ? actionDescriptor.ActionName
            : context.RouteData.Values["action"]?.ToString() ?? context.ActionDescriptor.DisplayName ?? "Unknown";

        string httpMethod = context.HttpContext.Request.Method;
        string path = context.HttpContext.Request.Path.Value ?? "/";
        Dictionary<string, object?> sanitizedParameters = LogDataSanitizer.SanitizeArguments(context.ActionArguments);

        logger.LogInformation(
            "Incoming request {HttpMethod} {Path} -> {Controller}.{Action} with parameters {@Parameters}",
            httpMethod,
            path,
            controllerName,
            actionName,
            sanitizedParameters);

        Stopwatch stopwatch = Stopwatch.StartNew();
        ActionExecutedContext executed = await next();
        stopwatch.Stop();

        long elapsedMs = stopwatch.ElapsedMilliseconds;

        if (executed.Exception != null && !executed.ExceptionHandled)
        {
            logger.LogError(
                executed.Exception,
                "Controller {Controller}.{Action} threw unhandled exception after {ElapsedMs}ms",
                controllerName,
                actionName,
                elapsedMs);
            return;
        }

        (int statusCode, object? errorDetail) = ExtractResultDetails(executed.Result, context.HttpContext.Response.StatusCode);

        if (statusCode >= 500)
        {
            logger.LogError(
                "Controller {Controller}.{Action} returned error {StatusCode} after {ElapsedMs}ms. Error: {@Error}",
                controllerName,
                actionName,
                statusCode,
                elapsedMs,
                errorDetail);
        }
        else if (statusCode >= 400)
        {
            logger.LogWarning(
                "Controller {Controller}.{Action} returned error {StatusCode} after {ElapsedMs}ms. Error: {@Error}",
                controllerName,
                actionName,
                statusCode,
                elapsedMs,
                errorDetail);
        }
        else
        {
            logger.LogInformation(
                "Controller {Controller}.{Action} completed with {StatusCode} in {ElapsedMs}ms",
                controllerName,
                actionName,
                statusCode,
                elapsedMs);
        }
    }

    private static (int StatusCode, object? ErrorDetail) ExtractResultDetails(IActionResult? result, int fallbackStatusCode)
    {
        switch (result)
        {
            case ObjectResult obj:
            {
                int status = obj.StatusCode ?? fallbackStatusCode;
                object? error = status >= 400 ? LogDataSanitizer.SanitizeValue(obj.Value) : null;
                return (status, error);
            }
            case StatusCodeResult statusResult:
                return (statusResult.StatusCode, null);
            case ForbidResult:
                return (StatusCodes.Status403Forbidden, null);
            case ChallengeResult:
                return (StatusCodes.Status401Unauthorized, null);
            default:
                return (fallbackStatusCode, null);
        }
    }
}
