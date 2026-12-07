using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace Microservice.identity.Errors;

// Single place that turns an exception into an RFC 7807 problem response.
// Shared by the middleware and the IExceptionHandler so both produce the same shape.
public static class ProblemResponse
{
    public const string ContentType = "application/problem+json";

    // camelCase keys, and null fields are omitted.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static Task WriteAsync(HttpContext context, Exception exception, bool isDevelopment, CancellationToken cancellationToken = default)
    {
        var (status, title, exposeMessage) = Describe(exception);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Instance = context.Request.Path,
            // Internal exception messages are only shown in Development. Client errors show their own message.
            Detail = exposeMessage || (isDevelopment && status == StatusCodes.Status500InternalServerError)
                ? exception.Message
                : null
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(problem, JsonOptions, ContentType, cancellationToken);
    }

    // Maps exception types to HTTP status codes. Anything unrecognised becomes a generic 500.
    private static (int Status, string Title, bool ExposeMessage) Describe(Exception exception) => exception switch
    {
        ArgumentException => (StatusCodes.Status400BadRequest, "The request contains invalid data.", true),
        KeyNotFoundException => (StatusCodes.Status404NotFound, "The requested resource was not found.", false),
        UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "You do not have permission to perform this action.", false),
        Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "The resource was modified by another request. Please retry.", false),
        Microsoft.EntityFrameworkCore.DbUpdateException => (StatusCodes.Status409Conflict, "The request conflicts with existing data.", false),
        _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", false)
    };
}
