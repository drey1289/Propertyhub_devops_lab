using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace PropertyHub.Web.Services;

public sealed class ApiExceptionFilter(ILogger<ApiExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var exception = context.Exception;
        if (exception is ApiException { Status: HttpStatusCode.Unauthorized })
        {
            context.Result = new ChallengeResult();
        }
        else if (exception is ApiException { Status: HttpStatusCode.NotFound or HttpStatusCode.Forbidden } api)
        {
            context.Result = new StatusCodeResult((int)api.Status);
        }
        else if (exception is ApiException or HttpRequestException or JsonException ||
            (exception is OperationCanceledException && !context.HttpContext.RequestAborted.IsCancellationRequested))
        {
            logger.LogWarning(exception, "Property API request failed for {Path}", context.HttpContext.Request.Path);
            context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
        }
    }
}

public sealed class ApiHealth(IHttpClientFactory clients) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        using var client = clients.CreateClient("PropertyHub");
        using var response = await client.GetAsync("health", ct);
        return response.IsSuccessStatusCode ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
    }
}
