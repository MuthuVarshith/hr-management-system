using System.Text.Json;
using HRManagement.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace HRManagement.Api.Middleware;

/// <summary>
/// Translates domain exceptions into RFC 7807 responses. Keeping this in one place means a
/// controller never has to decide a status code, and no stack trace ever reaches a client.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await WriteProblemAsync(context, ex);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            BusinessRuleException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        // The trace id is returned so a user can quote it in a report and it can be found in the
        // logs, without the response carrying any internal detail.
        var traceId = context.TraceIdentifier;

        if (status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception. TraceId={TraceId}", traceId);
        }
        else
        {
            _logger.LogInformation(
                "Request rejected with {Status}: {Message}. TraceId={TraceId}", status, exception.Message, traceId);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            // A 500 says nothing specific: the cause is in the logs, not in the response body.
            Detail = status == StatusCodes.Status500InternalServerError ? null : exception.Message,
            Instance = context.Request.Path
        };

        problem.Extensions["traceId"] = traceId;

        if (context.Response.HasStarted)
        {
            _logger.LogWarning("Response already started; cannot write problem details. TraceId={TraceId}", traceId);
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, JsonOptions));
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
}
