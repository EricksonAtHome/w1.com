using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;

namespace ArabicDiraco.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var sub = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                      ?? _httpContextAccessor.HttpContext?.User?.FindFirst("sub")?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }

    public string? Email => _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Email)?.Value
                            ?? _httpContextAccessor.HttpContext?.User?.FindFirst("email")?.Value;

    public UserRole? Role
    {
        get
        {
            var roleStr = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(roleStr, out var role) ? role : null;
        }
    }

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(UserRole role) => Role == role;
}

public class AuditService : IAuditService
{
    private readonly IApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuditService> _logger;

    private readonly ArabicDiraco.Application.Cms.ICmsRequestContext? _platformContext;

    public AuditService(
        IApplicationDbContext db,
        ICurrentUserService currentUser,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuditService> logger,
        ArabicDiraco.Application.Cms.ICmsRequestContext? platformContext = null)
    {
        _db = db;
        _currentUser = currentUser;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _platformContext = platformContext;
    }

    public async Task LogAsync(string action, string entityName, string? entityId = null, object? details = null, CancellationToken ct = default)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var ip = httpContext?.Connection?.RemoteIpAddress?.ToString();
        var userAgent = httpContext?.Request?.Headers["User-Agent"].ToString();

        var log = new AuditLog
        {
            UserId = _currentUser.UserId,
            UserEmail = _currentUser.Email,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            DetailsJson = details != null ? JsonSerializer.Serialize(details) : null,
            IpAddress = ip,
            UserAgent = userAgent != null ? (userAgent.Length > 200 ? userAgent[..200] : userAgent) : null,
            TimestampUtc = DateTime.UtcNow,
            ActorType = _platformContext?.ActorType ?? (_currentUser.UserId is null ? "system" : "user"),
            ActorId = _platformContext?.ActorId,
            OnBehalfOfUserId = _platformContext?.OnBehalfOfUserId,
            ApprovalId = _platformContext?.Approval?.RequestId,
            Outcome = "success"
        };

        _logger.LogInformation("AUDIT [{Action}] on {Entity} ({EntityId}) by User {UserEmail} from IP {Ip}",
            action, entityName, entityId, _currentUser.Email ?? "Anonymous", ip ?? "Unknown");

        _db.AuditLogs.Add(log);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist audit log to database.");
        }
    }
}

public class RedisCacheService : ICacheService
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly IDatabase? _db;
    private readonly ConcurrentDictionary<string, (object Value, DateTime ExpiresAt)> _memoryCache = new();
    private readonly ILogger<RedisCacheService> _logger;

    public RedisCacheService(IConfiguration config, ILogger<RedisCacheService> logger)
    {
        _logger = logger;
        var connectionString = config.GetConnectionString("Redis");

        if (!string.IsNullOrWhiteSpace(connectionString) && connectionString != "none")
        {
            try
            {
                var options = ConfigurationOptions.Parse(connectionString);
                options.AbortOnConnectFail = false;
                options.ConnectTimeout = 2000;
                _redis = ConnectionMultiplexer.Connect(options);
                _db = _redis.GetDatabase();
                _logger.LogInformation("Connected to Redis cache at {Endpoint}", connectionString);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not connect to Redis. Falling back to in-memory caching.");
            }
        }
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        if (_db != null && _redis != null && _redis.IsConnected)
        {
            try
            {
                var val = await _db.StringGetAsync(key);
                if (val.HasValue)
                {
                    return JsonSerializer.Deserialize<T>(val!);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis error during GetAsync for key {Key}. Using memory fallback.", key);
            }
        }

        if (_memoryCache.TryGetValue(key, out var cached))
        {
            if (cached.ExpiresAt > DateTime.UtcNow && cached.Value is T typedVal)
                return typedVal;
            _memoryCache.TryRemove(key, out _);
        }

        return default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        var exp = expiry ?? TimeSpan.FromMinutes(10);

        if (_db != null && _redis != null && _redis.IsConnected)
        {
            try
            {
                var json = JsonSerializer.Serialize(value);
                await _db.StringSetAsync(key, json, exp);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis error during SetAsync for key {Key}. Using memory fallback.", key);
            }
        }

        _memoryCache[key] = (value!, DateTime.UtcNow.Add(exp));
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        if (_db != null && _redis != null && _redis.IsConnected)
        {
            try
            {
                await _db.KeyDeleteAsync(key);
            }
            catch { }
        }

        _memoryCache.TryRemove(key, out _);
    }
}

/// <summary>
/// No email provider is connected: messages are only written to the log. One-time tokens (verification, password reset)
/// are logged only in development, because anyone who can read production logs could otherwise use them.
/// </summary>
public class EmailService : IEmailService
{
    private readonly ILogger<EmailService> _logger;
    private readonly bool _showTokens;

    public EmailService(ILogger<EmailService> logger, Microsoft.Extensions.Hosting.IHostEnvironment environment)
    {
        _logger = logger;
        _showTokens = environment.EnvironmentName is "Development" or "Testing";
    }

    private string Token(string token) => _showTokens ? token : "[not logged]";

    public Task SendEmailConfirmationAsync(string toEmail, string token, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Account Verification] to {Email}: Verification token: {Token}", toEmail, Token(token));
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string toEmail, string token, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Password Reset] to {Email}: Reset token: {Token}", toEmail, Token(token));
        return Task.CompletedTask;
    }

    public Task SendWelcomeEmailAsync(string toEmail, string displayName, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Welcome to Arabic Diraco] to {Email}: Welcome {DisplayName}! Your decentralized and creator-first media journey begins.", toEmail, displayName);
        return Task.CompletedTask;
    }

    public Task SendSecurityAlertAsync(string toEmail, string alertType, string details, CancellationToken ct = default)
    {
        _logger.LogWarning("EMAIL [Security Alert: {AlertType}] to {Email}: Details: {Details}", alertType, toEmail, details);
        return Task.CompletedTask;
    }

    public Task SendCreatorVerificationResultAsync(string toEmail, bool isApproved, string? notes, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Creator Verification] to {Email}: Result: {Result}. Notes: {Notes}", toEmail, isApproved ? "Approved" : "Rejected", notes ?? "None");
        return Task.CompletedTask;
    }

    public Task SendSubscriptionConfirmationAsync(string toEmail, string creatorName, decimal amount, string currency, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Subscription Activated] to {Email}: You are now subscribed to {CreatorName} for {Amount} {Currency}/month.", toEmail, creatorName, amount, currency);
        return Task.CompletedTask;
    }

    public Task SendPaymentReceiptAsync(string toEmail, string transactionId, decimal amount, string currency, CancellationToken ct = default)
    {
        _logger.LogInformation("EMAIL [Payment Receipt] to {Email}: Transaction {TxId} succeeded: {Amount} {Currency}.", toEmail, transactionId, amount, currency);
        return Task.CompletedTask;
    }
}

