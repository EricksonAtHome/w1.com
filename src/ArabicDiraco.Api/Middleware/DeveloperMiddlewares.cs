using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Api.Middleware;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public class DeprecatedApiAttribute : Attribute
{
    public string SunsetDate { get; }
    public string? MigrationUrl { get; }

    public DeprecatedApiAttribute(string sunsetDate, string? migrationUrl = null)
    {
        SunsetDate = sunsetDate;
        MigrationUrl = migrationUrl;
    }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class RequireScopeAttribute : Attribute, IAsyncActionFilter
{
    public string Scope { get; }

    public RequireScopeAttribute(string scope)
    {
        Scope = scope;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;

        // Internal admins bypass scope checks
        if (user.IsInRole("Admin") || user.IsInRole("SuperAdmin"))
        {
            await next();
            return;
        }

        // If authenticated via ApiKey or OAuth, check scopes
        var isApiKey = user.HasClaim(c => c.Type == "api_key_id");
        var hasOAuthScopes = user.HasClaim(c => c.Type == "scope");

        if (isApiKey || hasOAuthScopes)
        {
            var userScopes = user.FindAll("scope")
                .SelectMany(c => c.Value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var isAuthorized = userScopes.Contains(Scope) ||
                               userScopes.Contains("*") ||
                               (Scope.EndsWith(":read") && userScopes.Contains(Scope.Replace(":read", ":write")));

            if (!isAuthorized)
            {
                var requestId = context.HttpContext.Items["RequestId"]?.ToString() ?? context.HttpContext.TraceIdentifier;
                context.Result = new ObjectResult(new
                {
                    success = false,
                    error = new
                    {
                        code = "INSUFFICIENT_SCOPE",
                        message = $"Access denied. Required scope: '{Scope}'."
                    },
                    requestId
                })
                {
                    StatusCode = (int)HttpStatusCode.Forbidden
                };
                return;
            }
        }

        await next();
    }
}

public class DeveloperAuthenticationMiddleware
{
    private readonly RequestDelegate _next;

    public DeveloperAuthenticationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider, IHostEnvironment env)
    {
        // 1. Check for API key in X-API-Key or Authorization header
        string? apiKey = null;
        if (context.Request.Headers.TryGetValue("X-API-Key", out var headerVal) && !string.IsNullOrWhiteSpace(headerVal))
        {
            apiKey = headerVal.ToString().Trim();
        }
        else if (context.Request.Headers.TryGetValue("Authorization", out var authVal))
        {
            var authStr = authVal.ToString().Trim();
            if (authStr.StartsWith("ApiKey ", StringComparison.OrdinalIgnoreCase))
            {
                apiKey = authStr["ApiKey ".Length..].Trim();
            }
            else if (authStr.StartsWith("Bearer arabicdiraco_live_", StringComparison.OrdinalIgnoreCase) ||
                     authStr.StartsWith("Bearer arabicdiraco_test_", StringComparison.OrdinalIgnoreCase))
            {
                apiKey = authStr["Bearer ".Length..].Trim();
            }
        }

        if (!string.IsNullOrEmpty(apiKey))
        {
            using var scope = serviceProvider.CreateScope();
            var apiKeyService = scope.ServiceProvider.GetRequiredService<IApiKeyService>();

            var isSandbox = apiKey.StartsWith("arabicdiraco_test_", StringComparison.OrdinalIgnoreCase);
            var expectedEnv = isSandbox ? AppEnvironment.Sandbox : AppEnvironment.Production;

            var validatedKey = await apiKeyService.ValidateApiKeyAsync(apiKey, expectedEnv);
            if (validatedKey != null && validatedKey.Application != null)
            {
                var app = validatedKey.Application;
                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, app.DeveloperAccountId.ToString()),
                    new("app_id", app.Id.ToString()),
                    new("api_key_id", validatedKey.Id.ToString()),
                    new("client_id", app.ClientId),
                    new("tier", app.RateLimitTier.ToString()),
                    new("environment", app.Environment.ToString())
                };

                // Add scopes
                var scopes = validatedKey.Scopes.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var s in scopes)
                {
                    claims.Add(new Claim("scope", s.Trim()));
                }

                var identity = new ClaimsIdentity(claims, "ApiKey");
                context.User = new ClaimsPrincipal(identity);
                context.Items["DeveloperApplicationId"] = app.Id;
                context.Items["ApiKeyId"] = validatedKey.Id;
                context.Items["RateLimitTier"] = app.RateLimitTier;
            }
        }

        await _next(context);
    }
}

public class DeveloperRateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private static readonly ConcurrentDictionary<string, RateLimitBucket> Buckets = new();

    public DeveloperRateLimitingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IHostEnvironment env)
    {
        if (context.Items.TryGetValue("DeveloperApplicationId", out var appIdObj) && appIdObj is Guid appId)
        {
            var isTesting = env.IsEnvironment("Testing");
            var factor = isTesting ? 1000 : 1;

            var tier = context.Items.TryGetValue("RateLimitTier", out var tierObj) && tierObj is RateLimitTier t
                ? t
                : RateLimitTier.Free;

            var limit = tier switch
            {
                RateLimitTier.Pro => 300 * factor,
                RateLimitTier.Partner => 1200 * factor,
                RateLimitTier.Internal => 10000 * factor,
                _ => 60 * factor // Free
            };

            var key = $"dev_app_{appId:N}";
            var bucket = Buckets.GetOrAdd(key, _ => new RateLimitBucket(limit, TimeSpan.FromMinutes(1)));

            var (allowed, remaining, resetTime) = bucket.TryConsume();

            context.Response.Headers["X-RateLimit-Limit"] = limit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = Math.Max(0, remaining).ToString();
            context.Response.Headers["X-RateLimit-Reset"] = resetTime.ToUnixTimeSeconds().ToString();

            if (!allowed)
            {
                var requestId = context.Items["RequestId"]?.ToString() ?? context.TraceIdentifier;
                context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                context.Response.Headers["Retry-After"] = "60";
                context.Response.ContentType = "application/json";

                var err = new
                {
                    success = false,
                    error = new
                    {
                        code = "RATE_LIMIT_EXCEEDED",
                        message = $"Rate limit exceeded for tier '{tier}'. Limit is {limit} requests per minute."
                    },
                    requestId
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(err));
                return;
            }
        }

        await _next(context);
    }

    private class RateLimitBucket
    {
        private readonly int _capacity;
        private readonly TimeSpan _window;
        private int _tokens;
        private DateTimeOffset _windowEnd;
        private readonly object _lock = new();

        public RateLimitBucket(int capacity, TimeSpan window)
        {
            _capacity = capacity;
            _window = window;
            _tokens = capacity;
            _windowEnd = DateTimeOffset.UtcNow.Add(window);
        }

        public (bool Allowed, int Remaining, DateTimeOffset ResetTime) TryConsume()
        {
            lock (_lock)
            {
                var now = DateTimeOffset.UtcNow;
                if (now >= _windowEnd)
                {
                    _tokens = _capacity;
                    _windowEnd = now.Add(_window);
                }

                if (_tokens > 0)
                {
                    _tokens--;
                    return (true, _tokens, _windowEnd);
                }

                return (false, 0, _windowEnd);
            }
        }
    }
}

public class ApiUsageTrackingMiddleware
{
    private readonly RequestDelegate _next;

    public ApiUsageTrackingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IServiceProvider serviceProvider)
    {
        var sw = Stopwatch.StartNew();

        await _next(context);

        sw.Stop();

        // Track usage if request is an API request
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("/api/v1/status", StringComparison.OrdinalIgnoreCase))
        {
            var appId = context.Items.TryGetValue("DeveloperApplicationId", out var appIdObj) && appIdObj is Guid aId
                ? aId
                : Guid.Empty;

            var keyId = context.Items.TryGetValue("ApiKeyId", out var keyIdObj) && keyIdObj is Guid kId
                ? (Guid?)kId
                : null;

            var subClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var userId = Guid.TryParse(subClaim, out var uId) ? (Guid?)uId : null;

            // Only log if associated with a developer application or authenticated user
            if (appId != Guid.Empty || userId.HasValue)
            {
                try
                {
                    using var scope = serviceProvider.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

                    db.ApiUsageEvents.Add(new ApiUsageEvent
                    {
                        ApplicationId = appId != Guid.Empty ? appId : Guid.Empty,
                        ApiKeyId = keyId,
                        UserId = userId,
                        Endpoint = path.Length > 200 ? path[..200] : path,
                        Method = context.Request.Method,
                        StatusCode = context.Response.StatusCode,
                        ResponseTimeMs = sw.ElapsedMilliseconds,
                        TimestampUtc = DateTime.UtcNow
                    });

                    await db.SaveChangesAsync();
                }
                catch
                {
                    // Fail silently for usage telemetry to avoid interrupting request pipeline
                }
            }
        }
    }
}

public class ApiDeprecationMiddleware
{
    private readonly RequestDelegate _next;

    public ApiDeprecationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var endpoint = context.GetEndpoint();
        var deprecation = endpoint?.Metadata.GetMetadata<DeprecatedApiAttribute>();

        if (deprecation != null)
        {
            context.Response.Headers["Deprecation"] = "true";
            context.Response.Headers["Sunset"] = deprecation.SunsetDate;
            if (!string.IsNullOrEmpty(deprecation.MigrationUrl))
            {
                context.Response.Headers["Link"] = $"<{deprecation.MigrationUrl}>; rel=\"sunset\"";
            }
        }

        await _next(context);
    }
}
