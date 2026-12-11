using System.Net;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Serilog.Context;
using ArabicDiraco.Application.Common;

namespace ArabicDiraco.Api.Middleware;

public class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    public const string CorrelationIdHeader = "X-Request-ID";

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string correlationId;
        if (context.Request.Headers.TryGetValue(CorrelationIdHeader, out var headerValue) && !string.IsNullOrWhiteSpace(headerValue))
        {
            correlationId = headerValue.ToString();
        }
        else
        {
            correlationId = Guid.NewGuid().ToString("N");
        }

        context.Items["RequestId"] = correlationId;
        context.Response.Headers[CorrelationIdHeader] = correlationId;

        using (LogContext.PushProperty("RequestId", correlationId))
        {
            await _next(context);
        }
    }
}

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
            var requestId = context.Items["RequestId"]?.ToString() ?? context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception processing HTTP request: {Path} [RequestId: {RequestId}]", context.Request.Path, requestId);
            await HandleExceptionAsync(context, ex, requestId);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context, Exception exception, string requestId)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, errorCode, errorMessage) = exception switch
        {
            ValidationException validationEx => (
                (int)HttpStatusCode.BadRequest,
                "VALIDATION_ERROR",
                string.Join("; ", validationEx.Errors.Select(e => e.ErrorMessage))
            ),
            KeyNotFoundException notFoundEx => (
                (int)HttpStatusCode.NotFound,
                "RESOURCE_NOT_FOUND",
                notFoundEx.Message
            ),
            UnauthorizedAccessException unauthorizedEx => (
                (int)HttpStatusCode.Unauthorized,
                "UNAUTHORIZED",
                unauthorizedEx.Message
            ),
            InvalidOperationException invalidOpEx => (
                (int)HttpStatusCode.BadRequest,
                "INVALID_OPERATION",
                invalidOpEx.Message
            ),
            _ => (
                (int)HttpStatusCode.InternalServerError,
                "INTERNAL_ERROR",
                "An unexpected server error occurred."
            )
        };

        context.Response.StatusCode = statusCode;
        var response = new
        {
            success = false,
            error = new
            {
                code = errorCode,
                message = errorMessage
            },
            requestId = requestId
        };

        var json = JsonSerializer.Serialize(response);
        await context.Response.WriteAsync(json);
    }
}

public class MaintenanceModeMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IOptionsMonitor<MaintenanceModeOptions> _options;

    public MaintenanceModeMiddleware(RequestDelegate next, IOptionsMonitor<MaintenanceModeOptions> options)
    {
        _next = next;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var options = _options.CurrentValue;
        if (options.Enabled)
        {
            var path = context.Request.Path.Value ?? string.Empty;
            var isAllowedPath = options.AllowedPathPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

            // Allow safe read inspection paths
            if (!isAllowedPath)
            {
                // If it's a mutation operation (POST, PUT, DELETE, PATCH)
                var method = context.Request.Method.ToUpperInvariant();
                if (method != "GET" && method != "HEAD" && method != "OPTIONS")
                {
                    // Allow Admin / SuperAdmin to bypass maintenance mode
                    var isAdmin = context.User.IsInRole("Admin") || context.User.IsInRole("SuperAdmin");
                    if (!isAdmin)
                    {
                        var requestId = context.Items["RequestId"]?.ToString() ?? context.TraceIdentifier;
                        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
                        context.Response.ContentType = "application/json";

                        var response = new
                        {
                            success = false,
                            error = new
                            {
                                code = "SERVICE_MAINTENANCE",
                                message = options.Message
                            },
                            requestId = requestId
                        };

                        await context.Response.WriteAsync(JsonSerializer.Serialize(response));
                        return;
                    }
                }
            }
        }

        await _next(context);
    }
}

public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
        context.Response.Headers.Append("X-Frame-Options", "DENY");
        context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
        context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
        context.Response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
        context.Response.Headers.Append("Content-Security-Policy", "default-src 'self'; frame-ancestors 'none';");

        await _next(context);
    }
}
