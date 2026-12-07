using Microservice.identity.Errors;
using Microsoft.Extensions.Hosting;

namespace Microservice.identity.Middleware;

// Outermost middleware. Catches anything thrown by later middleware or endpoints and writes a ProblemDetails response.
public class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        // A client that disconnects cancels the request. That is not a server error, so it is not logged or rewritten.
        catch (Exception ex) when (!(ex is OperationCanceledException && context.RequestAborted.IsCancellationRequested))
        {
            logger.LogError(ex, "Unhandled exception for {Method} {Path}.",
                context.Request.Method, context.Request.Path);

            // Once headers are sent, a JSON error body can no longer be written. Let the server abort the connection.
            if (context.Response.HasStarted)
            {
                throw;
            }

            await ProblemResponse.WriteAsync(context, ex, environment.IsDevelopment());
        }
    }
}
