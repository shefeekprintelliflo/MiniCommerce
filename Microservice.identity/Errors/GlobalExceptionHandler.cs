using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Hosting;

namespace Microservice.identity.Errors;

// Framework-level global handler. UseExceptionHandler() calls this for any exception that escapes the pipeline.
public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        logger.LogError(exception, "Unhandled exception for {Method} {Path}.",
            httpContext.Request.Method, httpContext.Request.Path);

        await ProblemResponse.WriteAsync(httpContext, exception, environment.IsDevelopment(), cancellationToken);
        return true;
    }
}
