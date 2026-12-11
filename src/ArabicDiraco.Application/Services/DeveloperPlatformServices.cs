using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.DTOs;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Application.Services;

public class DeveloperAccountService : IDeveloperAccountService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<DeveloperAccountService> _logger;

    public DeveloperAccountService(IApplicationDbContext db, ILogger<DeveloperAccountService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<DeveloperAccountDto?> GetMyAccountAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == userId, ct);

        return account == null ? null : MapToDto(account);
    }

    public async Task<DeveloperAccountDto> CreateAccountAsync(Guid userId, CreateDeveloperAccountRequest request, CancellationToken ct = default)
    {
        var exists = await _db.DeveloperAccounts.AnyAsync(a => a.UserId == userId, ct);
        if (exists)
        {
            throw new InvalidOperationException("Developer account already exists for this user.");
        }

        var account = new DeveloperAccount
        {
            UserId = userId,
            DisplayName = request.DisplayName,
            CompanyName = request.CompanyName,
            Website = request.Website,
            Description = request.Description,
            Status = DeveloperAccountStatus.Active
        };

        _db.DeveloperAccounts.Add(account);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Developer account created for user {UserId}", userId);
        return MapToDto(account);
    }

    public async Task<DeveloperAccountDto> UpdateAccountAsync(Guid userId, UpdateDeveloperAccountRequest request, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null)
        {
            throw new KeyNotFoundException("Developer account not found.");
        }

        account.DisplayName = request.DisplayName;
        account.CompanyName = request.CompanyName;
        account.Website = request.Website;
        account.Description = request.Description;
        account.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapToDto(account);
    }

    private static DeveloperAccountDto MapToDto(DeveloperAccount a) => new(
        a.Id,
        a.UserId,
        a.DisplayName,
        a.CompanyName,
        a.Website,
        a.Description,
        a.Status.ToString().ToUpperInvariant(),
        a.CreatedAtUtc
    );
}

public class DeveloperApplicationService : IDeveloperApplicationService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<DeveloperApplicationService> _logger;

    public DeveloperApplicationService(IApplicationDbContext db, ILogger<DeveloperApplicationService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<DeveloperApplicationDto>> GetMyApplicationsAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) return new List<DeveloperApplicationDto>();

        var apps = await _db.DeveloperApplications
            .AsNoTracking()
            .Where(a => a.DeveloperAccountId == account.Id)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return apps.Select(MapToDto).ToList();
    }

    public async Task<DeveloperApplicationDto> GetApplicationByIdAsync(Guid userId, Guid appId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) throw new KeyNotFoundException("Developer account not found.");

        var app = await _db.DeveloperApplications
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == appId && a.DeveloperAccountId == account.Id, ct);

        if (app == null) throw new KeyNotFoundException("Application not found.");
        return MapToDto(app);
    }

    public async Task<CreatedApplicationResponse> CreateApplicationAsync(Guid userId, CreateDeveloperApplicationRequest request, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null)
        {
            // Auto-provision developer account if user doesn't have one yet
            account = new DeveloperAccount
            {
                UserId = userId,
                DisplayName = "Developer Account",
                Status = DeveloperAccountStatus.Active
            };
            _db.DeveloperAccounts.Add(account);
            await _db.SaveChangesAsync(ct);
        }

        var clientId = $"arabicdiraco_app_{Guid.NewGuid():N}";
        var rawClientSecret = $"arabicdiraco_sec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var secretHash = HashSecret(rawClientSecret);

        var env = Enum.TryParse<AppEnvironment>(request.Environment, true, out var parsedEnv) ? parsedEnv : AppEnvironment.Production;
        var clientType = Enum.TryParse<ClientType>(request.ClientType, true, out var parsedType) ? parsedType : ClientType.Confidential;

        var app = new DeveloperApplication
        {
            DeveloperAccountId = account.Id,
            Name = request.Name,
            Description = request.Description,
            Website = request.Website,
            CallbackUrl = request.CallbackUrl,
            Environment = env,
            ClientType = clientType,
            Classification = AppClassification.Developer,
            RateLimitTier = RateLimitTier.Free,
            Status = AppStatus.Active,
            ClientId = clientId,
            ClientSecretHash = clientType == ClientType.Confidential ? secretHash : null
        };

        _db.DeveloperApplications.Add(app);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created developer application {AppId} (ClientId: {ClientId})", app.Id, app.ClientId);
        return new CreatedApplicationResponse(MapToDto(app), clientType == ClientType.Confidential ? rawClientSecret : null);
    }

    public async Task<DeveloperApplicationDto> UpdateApplicationAsync(Guid userId, Guid appId, UpdateDeveloperApplicationRequest request, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) throw new KeyNotFoundException("Developer account not found.");

        var app = await _db.DeveloperApplications.FirstOrDefaultAsync(a => a.Id == appId && a.DeveloperAccountId == account.Id, ct);
        if (app == null) throw new KeyNotFoundException("Application not found.");

        app.Name = request.Name;
        app.Description = request.Description;
        app.Website = request.Website;
        app.CallbackUrl = request.CallbackUrl;
        app.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapToDto(app);
    }

    public async Task<bool> DeleteApplicationAsync(Guid userId, Guid appId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) return false;

        var app = await _db.DeveloperApplications.FirstOrDefaultAsync(a => a.Id == appId && a.DeveloperAccountId == account.Id, ct);
        if (app == null) return false;

        app.IsDeleted = true;
        app.DeletedAtUtc = DateTime.UtcNow;
        app.Status = AppStatus.Suspended;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<RotateClientSecretResponse> RotateClientSecretAsync(Guid userId, Guid appId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) throw new KeyNotFoundException("Developer account not found.");

        var app = await _db.DeveloperApplications.FirstOrDefaultAsync(a => a.Id == appId && a.DeveloperAccountId == account.Id, ct);
        if (app == null) throw new KeyNotFoundException("Application not found.");

        var rawClientSecret = $"arabicdiraco_sec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var newHash = HashSecret(rawClientSecret);

        // Keep previous secret valid for 7 days grace period for zero-downtime rotation
        app.PreviousClientSecretHash = app.ClientSecretHash;
        app.PreviousClientSecretExpiresAtUtc = DateTime.UtcNow.AddDays(7);
        app.ClientSecretHash = newHash;
        app.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Rotated client secret for application {AppId}", appId);

        return new RotateClientSecretResponse(app.ClientId, rawClientSecret, app.PreviousClientSecretExpiresAtUtc);
    }

    public async Task<bool> ValidateClientCredentialsAsync(string clientId, string clientSecret, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications.FirstOrDefaultAsync(a => a.ClientId == clientId, ct);
        if (app == null || app.Status != AppStatus.Active) return false;

        var hash = HashSecret(clientSecret);
        if (app.ClientSecretHash == hash) return true;

        // Check grace period previous secret
        if (!string.IsNullOrEmpty(app.PreviousClientSecretHash) &&
            app.PreviousClientSecretExpiresAtUtc.HasValue &&
            app.PreviousClientSecretExpiresAtUtc.Value > DateTime.UtcNow)
        {
            return app.PreviousClientSecretHash == hash;
        }

        return false;
    }

    public static string HashSecret(string secret)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();
    }

    private static DeveloperApplicationDto MapToDto(DeveloperApplication a) => new(
        a.Id,
        a.DeveloperAccountId,
        a.Name,
        a.Description,
        a.Website,
        a.CallbackUrl,
        a.Environment.ToString().ToUpperInvariant(),
        a.Status.ToString().ToUpperInvariant(),
        a.ClientType.ToString().ToUpperInvariant(),
        a.Classification.ToString().ToUpperInvariant(),
        a.RateLimitTier.ToString().ToUpperInvariant(),
        a.ClientId,
        a.CreatedAtUtc
    );
}

public class ApiKeyService : IApiKeyService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<ApiKeyService> _logger;

    public ApiKeyService(IApplicationDbContext db, ILogger<ApiKeyService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<CreatedApiKeyResponse> CreateApiKeyAsync(Guid userId, Guid appId, CreateApiKeyRequest request, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications
            .Include(a => a.DeveloperAccount)
            .FirstOrDefaultAsync(a => a.Id == appId, ct);

        if (app == null || app.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Application not found.");
        }

        var env = Enum.TryParse<AppEnvironment>(request.Environment, true, out var parsedEnv) ? parsedEnv : app.Environment;
        var prefix = env == AppEnvironment.Sandbox ? "arabicdiraco_test_" : "arabicdiraco_live_";
        var randomPart = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant();
        var plainTextKey = $"{prefix}{randomPart}";

        var secretHash = HashKey(plainTextKey);
        var keyPrefix = plainTextKey[..Math.Min(12, plainTextKey.Length)];

        var apiKey = new ApiKey
        {
            ApplicationId = app.Id,
            Name = request.Name,
            KeyPrefix = keyPrefix,
            SecretHash = secretHash,
            Environment = env,
            Status = ApiKeyStatus.Active,
            Scopes = !string.IsNullOrWhiteSpace(request.Scopes) ? request.Scopes : "news:read,podcasts:read,audio:read,books:read,radio:read",
            ExpiresAtUtc = request.ExpiresAtUtc
        };

        _db.ApiKeys.Add(apiKey);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created API key {KeyId} for app {AppId} ({Env})", apiKey.Id, appId, env);
        return new CreatedApiKeyResponse(MapToDto(apiKey), plainTextKey);
    }

    public async Task<bool> RevokeApiKeyAsync(Guid userId, Guid appId, Guid keyId, CancellationToken ct = default)
    {
        var key = await _db.ApiKeys
            .Include(k => k.Application)
            .ThenInclude(a => a!.DeveloperAccount)
            .FirstOrDefaultAsync(k => k.Id == keyId && k.ApplicationId == appId, ct);

        if (key == null || key.Application?.DeveloperAccount?.UserId != userId)
        {
            return false;
        }

        key.Status = ApiKeyStatus.Revoked;
        key.IsDeleted = true;
        key.DeletedAtUtc = DateTime.UtcNow;
        key.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Revoked API key {KeyId}", keyId);
        return true;
    }

    public async Task<ApiKey?> ValidateApiKeyAsync(string plainTextKey, AppEnvironment expectedEnv, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(plainTextKey)) return null;

        // Server-side environment isolation check
        var isTestKey = plainTextKey.StartsWith("arabicdiraco_test_");
        var isLiveKey = plainTextKey.StartsWith("arabicdiraco_live_");

        if (expectedEnv == AppEnvironment.Production && isTestKey) return null; // Sandbox keys rejected in production
        if (expectedEnv == AppEnvironment.Sandbox && isLiveKey) return null;    // Production keys rejected in sandbox

        var secretHash = HashKey(plainTextKey);
        var key = await _db.ApiKeys
            .Include(k => k.Application)
            .FirstOrDefaultAsync(k => k.SecretHash == secretHash, ct);

        if (key == null || key.Status != ApiKeyStatus.Active || key.IsDeleted) return null;
        if (key.ExpiresAtUtc.HasValue && key.ExpiresAtUtc.Value < DateTime.UtcNow)
        {
            key.Status = ApiKeyStatus.Expired;
            await _db.SaveChangesAsync(ct);
            return null;
        }

        if (key.Application == null || key.Application.Status != AppStatus.Active || key.Application.IsDeleted)
        {
            return null;
        }

        key.LastUsedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return key;
    }

    public static string HashKey(string key)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
    }

    private static ApiKeyDto MapToDto(ApiKey k) => new(
        k.Id,
        k.ApplicationId,
        k.KeyPrefix,
        k.Name,
        k.Environment.ToString().ToUpperInvariant(),
        k.Status.ToString().ToUpperInvariant(),
        k.Scopes,
        k.ExpiresAtUtc,
        k.LastUsedAtUtc,
        k.CreatedAtUtc
    );
}

public class OAuthService : IOAuthService
{
    private readonly IApplicationDbContext _db;
    private readonly IDeveloperApplicationService _appService;
    private readonly ITokenService _tokenService;
    private readonly ILogger<OAuthService> _logger;

    public OAuthService(
        IApplicationDbContext db,
        IDeveloperApplicationService appService,
        ITokenService tokenService,
        ILogger<OAuthService> logger)
    {
        _db = db;
        _appService = appService;
        _tokenService = tokenService;
        _logger = logger;
    }

    public async Task<OAuthConsentResponse> ProcessAuthorizationConsentAsync(Guid userId, OAuthConsentRequest request, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications.FirstOrDefaultAsync(a => a.ClientId == request.ClientId, ct);
        if (app == null || app.Status != AppStatus.Active)
        {
            return new OAuthConsentResponse(null, null, request.State, "unauthorized_client", "Client not found or suspended.");
        }

        if (!request.Approved)
        {
            return new OAuthConsentResponse(request.RedirectUri, null, request.State, "access_denied", "User denied authorization.");
        }

        var rawCode = $"arabicdiraco_code_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var codeHash = HashString(rawCode);

        var authCode = new OAuthAuthorizationCode
        {
            CodeHash = codeHash,
            ApplicationId = app.Id,
            UserId = userId,
            RedirectUri = request.RedirectUri,
            Scope = request.Scope,
            CodeChallenge = request.CodeChallenge,
            CodeChallengeMethod = request.CodeChallengeMethod,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(10)
        };

        _db.OAuthAuthorizationCodes.Add(authCode);
        await _db.SaveChangesAsync(ct);

        return new OAuthConsentResponse(request.RedirectUri, rawCode, request.State, null, null);
    }

    public async Task<OAuthTokenResponse> ExchangeTokenAsync(OAuthTokenRequest request, CancellationToken ct = default)
    {
        switch (request.GrantType)
        {
            case "authorization_code":
            {
                if (string.IsNullOrWhiteSpace(request.Code))
                {
                    throw new InvalidOperationException("Authorization code is required.");
                }

                var codeHash = HashString(request.Code);
                var authCode = await _db.OAuthAuthorizationCodes
                    .Include(c => c.Application)
                    .Include(c => c.User)
                    .FirstOrDefaultAsync(c => c.CodeHash == codeHash, ct);

                if (authCode == null || authCode.UsedAtUtc.HasValue || authCode.ExpiresAtUtc < DateTime.UtcNow)
                {
                    throw new UnauthorizedAccessException("Authorization code is invalid or expired.");
                }

                // PKCE Verification
                if (!string.IsNullOrEmpty(authCode.CodeChallenge))
                {
                    if (string.IsNullOrEmpty(request.CodeVerifier))
                    {
                        throw new UnauthorizedAccessException("code_verifier is required for PKCE flow.");
                    }

                    if (!VerifyPkce(request.CodeVerifier, authCode.CodeChallenge, authCode.CodeChallengeMethod))
                    {
                        throw new UnauthorizedAccessException("code_verifier does not match code_challenge.");
                    }
                }

                authCode.UsedAtUtc = DateTime.UtcNow;

                var user = authCode.User ?? await _db.Users.FindAsync(new object[] { authCode.UserId }, ct);
                if (user == null) throw new UnauthorizedAccessException("User not found.");

                var accessToken = _tokenService.GenerateAccessToken(user);
                var rawRefreshToken = $"arabicdiraco_rt_{Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant()}";

                var tokenRecord = new OAuthToken
                {
                    ApplicationId = authCode.ApplicationId,
                    UserId = authCode.UserId,
                    AccessTokenHash = HashString(accessToken),
                    RefreshTokenHash = HashString(rawRefreshToken),
                    Scope = authCode.Scope,
                    AccessTokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                    RefreshTokenExpiresAtUtc = DateTime.UtcNow.AddDays(30)
                };

                _db.OAuthTokens.Add(tokenRecord);
                await _db.SaveChangesAsync(ct);

                return new OAuthTokenResponse(accessToken, "Bearer", 900, rawRefreshToken, authCode.Scope);
            }

            case "refresh_token":
            {
                if (string.IsNullOrWhiteSpace(request.RefreshToken))
                {
                    throw new InvalidOperationException("refresh_token is required.");
                }

                var rtHash = HashString(request.RefreshToken);
                var tokenRecord = await _db.OAuthTokens
                    .Include(t => t.User)
                    .FirstOrDefaultAsync(t => t.RefreshTokenHash == rtHash, ct);

                if (tokenRecord == null)
                {
                    throw new UnauthorizedAccessException("Invalid refresh token.");
                }

                // Token Family Reuse Detection: if already revoked, revoke all tokens for this app/user!
                if (tokenRecord.IsRevoked)
                {
                    _logger.LogWarning("OAuth refresh token reuse detected! Invalidating all active tokens for app {AppId}", tokenRecord.ApplicationId);
                    var activeTokens = await _db.OAuthTokens
                        .Where(t => t.ApplicationId == tokenRecord.ApplicationId && t.UserId == tokenRecord.UserId && !t.IsRevoked)
                        .ToListAsync(ct);

                    foreach (var t in activeTokens)
                    {
                        t.IsRevoked = true;
                        t.RevokedAtUtc = DateTime.UtcNow;
                    }
                    await _db.SaveChangesAsync(ct);
                    throw new UnauthorizedAccessException("Refresh token reuse detected. All sessions revoked.");
                }

                if (tokenRecord.RefreshTokenExpiresAtUtc.HasValue && tokenRecord.RefreshTokenExpiresAtUtc.Value < DateTime.UtcNow)
                {
                    throw new UnauthorizedAccessException("Refresh token expired.");
                }

                // Rotate refresh token
                tokenRecord.IsRevoked = true;
                tokenRecord.RevokedAtUtc = DateTime.UtcNow;

                var user = tokenRecord.User ?? (tokenRecord.UserId.HasValue ? await _db.Users.FindAsync(new object[] { tokenRecord.UserId.Value }, ct) : null);
                if (user == null) throw new UnauthorizedAccessException("Associated user not found.");

                var newAccessToken = _tokenService.GenerateAccessToken(user);
                var newRefreshToken = $"arabicdiraco_rt_{Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant()}";

                var newTokenRecord = new OAuthToken
                {
                    ApplicationId = tokenRecord.ApplicationId,
                    UserId = tokenRecord.UserId,
                    AccessTokenHash = HashString(newAccessToken),
                    RefreshTokenHash = HashString(newRefreshToken),
                    Scope = tokenRecord.Scope,
                    AccessTokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                    RefreshTokenExpiresAtUtc = DateTime.UtcNow.AddDays(30)
                };

                _db.OAuthTokens.Add(newTokenRecord);
                await _db.SaveChangesAsync(ct);

                return new OAuthTokenResponse(newAccessToken, "Bearer", 900, newRefreshToken, tokenRecord.Scope);
            }

            case "client_credentials":
            {
                if (string.IsNullOrWhiteSpace(request.ClientId) || string.IsNullOrWhiteSpace(request.ClientSecret))
                {
                    throw new UnauthorizedAccessException("client_id and client_secret required for client_credentials grant.");
                }

                var isValid = await _appService.ValidateClientCredentialsAsync(request.ClientId, request.ClientSecret, ct);
                if (!isValid)
                {
                    throw new UnauthorizedAccessException("Invalid client credentials.");
                }

                var app = await _db.DeveloperApplications.FirstAsync(a => a.ClientId == request.ClientId, ct);
                var scope = !string.IsNullOrWhiteSpace(request.Scope) ? request.Scope : "news:read,podcasts:read,audio:read";

                // Server-to-server token
                var dummyUser = new User
                {
                    Id = Guid.Empty,
                    Email = $"{app.ClientId}@apps.diraco.internal",
                    Role = UserRole.User
                };
                var serverToken = _tokenService.GenerateAccessToken(dummyUser);

                return new OAuthTokenResponse(serverToken, "Bearer", 3600, null, scope);
            }

            default:
                throw new InvalidOperationException($"Unsupported grant_type: {request.GrantType}");
        }
    }

    public async Task<bool> RevokeTokenAsync(OAuthRevokeRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token)) return false;

        var hash = HashString(request.Token);
        var token = await _db.OAuthTokens
            .FirstOrDefaultAsync(t => t.AccessTokenHash == hash || t.RefreshTokenHash == hash, ct);

        if (token != null)
        {
            token.IsRevoked = true;
            token.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return true;
        }

        return false;
    }

    public static bool VerifyPkce(string codeVerifier, string codeChallenge, string? method)
    {
        if (string.Equals(method, "S256", StringComparison.OrdinalIgnoreCase))
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
            var computed = Convert.ToBase64String(hash)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
            return string.Equals(computed, codeChallenge, StringComparison.Ordinal);
        }

        // Plain
        return string.Equals(codeVerifier, codeChallenge, StringComparison.Ordinal);
    }

    public static string HashString(string input)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
    }
}

public class WebhookService : IWebhookService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<WebhookService> _logger;

    public WebhookService(IApplicationDbContext db, ILogger<WebhookService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<WebhookEndpointDto>> GetEndpointsAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) return new List<WebhookEndpointDto>();

        var endpoints = await _db.WebhookEndpoints
            .AsNoTracking()
            .Include(w => w.Application)
            .Where(w => w.Application!.DeveloperAccountId == account.Id)
            .OrderByDescending(w => w.CreatedAtUtc)
            .ToListAsync(ct);

        return endpoints.Select(MapToDto).ToList();
    }

    public async Task<CreatedWebhookEndpointResponse> CreateEndpointAsync(Guid userId, CreateWebhookEndpointRequest request, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications
            .Include(a => a.DeveloperAccount)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct);

        if (app == null || app.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Application not found.");
        }

        var rawSecret = $"whsec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var secretHash = DeveloperApplicationService.HashSecret(rawSecret);

        var endpoint = new WebhookEndpoint
        {
            ApplicationId = app.Id,
            Url = request.Url,
            SecretHash = secretHash,
            Events = string.Join(",", request.Events),
            Status = WebhookEndpointStatus.Active
        };

        _db.WebhookEndpoints.Add(endpoint);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Created webhook endpoint {EndpointId} for app {AppId}", endpoint.Id, app.Id);
        return new CreatedWebhookEndpointResponse(MapToDto(endpoint), rawSecret);
    }

    public async Task<WebhookEndpointDto> UpdateEndpointAsync(Guid userId, Guid endpointId, UpdateWebhookEndpointRequest request, CancellationToken ct = default)
    {
        var endpoint = await _db.WebhookEndpoints
            .Include(w => w.Application)
            .ThenInclude(a => a!.DeveloperAccount)
            .FirstOrDefaultAsync(w => w.Id == endpointId, ct);

        if (endpoint == null || endpoint.Application?.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Webhook endpoint not found.");
        }

        endpoint.Url = request.Url;
        if (request.Events != null && request.Events.Count > 0)
        {
            endpoint.Events = string.Join(",", request.Events);
        }
        if (!string.IsNullOrEmpty(request.Status) && Enum.TryParse<WebhookEndpointStatus>(request.Status, true, out var parsedStatus))
        {
            endpoint.Status = parsedStatus;
        }
        endpoint.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapToDto(endpoint);
    }

    public async Task<bool> DeleteEndpointAsync(Guid userId, Guid endpointId, CancellationToken ct = default)
    {
        var endpoint = await _db.WebhookEndpoints
            .Include(w => w.Application)
            .ThenInclude(a => a!.DeveloperAccount)
            .FirstOrDefaultAsync(w => w.Id == endpointId, ct);

        if (endpoint == null || endpoint.Application?.DeveloperAccount?.UserId != userId)
        {
            return false;
        }

        endpoint.IsDeleted = true;
        endpoint.DeletedAtUtc = DateTime.UtcNow;
        endpoint.Status = WebhookEndpointStatus.Disabled;
        await _db.SaveChangesAsync(ct);

        return true;
    }

    public async Task<RotateWebhookSecretResponse> RotateSecretAsync(Guid userId, Guid endpointId, CancellationToken ct = default)
    {
        var endpoint = await _db.WebhookEndpoints
            .Include(w => w.Application)
            .ThenInclude(a => a!.DeveloperAccount)
            .FirstOrDefaultAsync(w => w.Id == endpointId, ct);

        if (endpoint == null || endpoint.Application?.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Webhook endpoint not found.");
        }

        var rawSecret = $"whsec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        endpoint.SecretHash = DeveloperApplicationService.HashSecret(rawSecret);
        endpoint.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        return new RotateWebhookSecretResponse(endpoint.Id, rawSecret);
    }

    public async Task<WebhookDeliveryDto> TriggerTestWebhookAsync(Guid userId, Guid endpointId, string? eventType, CancellationToken ct = default)
    {
        var endpoint = await _db.WebhookEndpoints
            .Include(w => w.Application)
            .ThenInclude(a => a!.DeveloperAccount)
            .FirstOrDefaultAsync(w => w.Id == endpointId, ct);

        if (endpoint == null || endpoint.Application?.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Webhook endpoint not found.");
        }

        var evt = eventType ?? "test.event";
        var eventId = $"evt_test_{Guid.NewGuid():N}";
        var payload = JsonSerializer.Serialize(new
        {
            id = eventId,
            type = evt,
            version = "1",
            createdAt = DateTime.UtcNow,
            data = new
            {
                message = "This is an automated test webhook delivery from Arabic Diraco API Platform.",
                endpointId = endpoint.Id,
                applicationId = endpoint.ApplicationId
            }
        });

        var delivery = new WebhookDelivery
        {
            WebhookEndpointId = endpoint.Id,
            EventId = eventId,
            EventType = evt,
            PayloadJson = payload,
            Status = WebhookDeliveryStatus.Pending,
            Attempt = 0
        };

        _db.WebhookDeliveries.Add(delivery);
        await _db.SaveChangesAsync(ct);

        return new WebhookDeliveryDto(
            delivery.Id,
            delivery.WebhookEndpointId,
            delivery.EventId,
            delivery.EventType,
            delivery.Status.ToString().ToUpperInvariant(),
            delivery.Attempt,
            delivery.ResponseStatus,
            delivery.ResponseTimeMs,
            delivery.DeliveredAtUtc,
            delivery.NextRetryAtUtc,
            delivery.Error,
            delivery.CreatedAtUtc
        );
    }

    public async Task QueueWebhookEventAsync(string eventType, object data, CancellationToken ct = default)
    {
        var endpoints = await _db.WebhookEndpoints
            .Where(w => w.Status == WebhookEndpointStatus.Active && !w.IsDeleted)
            .ToListAsync(ct);

        var matching = endpoints.Where(e => e.Events.Split(',', StringSplitOptions.TrimEntries).Contains(eventType)).ToList();
        if (matching.Count == 0) return;

        var eventId = $"evt_{Guid.NewGuid():N}";
        var payload = JsonSerializer.Serialize(new
        {
            id = eventId,
            type = eventType,
            version = "1",
            createdAt = DateTime.UtcNow,
            data
        });

        foreach (var endpoint in matching)
        {
            _db.WebhookDeliveries.Add(new WebhookDelivery
            {
                WebhookEndpointId = endpoint.Id,
                EventId = eventId,
                EventType = eventType,
                PayloadJson = payload,
                Status = WebhookDeliveryStatus.Pending,
                Attempt = 0
            });
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<int> QueuePlatformEventAsync(string eventId, string eventType, int version, DateTime occurredAtUtc, System.Text.Json.Nodes.JsonObject data, CancellationToken ct = default)
    {
        var endpoints = await _db.WebhookEndpoints
            .Where(w => w.Status == WebhookEndpointStatus.Active && !w.IsDeleted)
            .ToListAsync(ct);
        var matching = endpoints.Where(e => e.Events.Split(',', StringSplitOptions.TrimEntries).Contains(eventType)).ToList();
        if (matching.Count == 0) return 0;

        var ids = matching.Select(e => e.Id).ToList();
        var already = await _db.WebhookDeliveries.Where(d => d.EventId == eventId && ids.Contains(d.WebhookEndpointId))
            .Select(d => d.WebhookEndpointId).ToListAsync(ct);
        var payload = JsonSerializer.Serialize(new
        {
            id = eventId,
            type = eventType,
            version = version.ToString(System.Globalization.CultureInfo.InvariantCulture),
            createdAt = occurredAtUtc,
            data
        });

        var queued = 0;
        foreach (var endpoint in matching.Where(e => !already.Contains(e.Id)))
        {
            _db.WebhookDeliveries.Add(new WebhookDelivery
            {
                WebhookEndpointId = endpoint.Id,
                EventId = eventId,
                EventType = eventType,
                PayloadJson = payload,
                Status = WebhookDeliveryStatus.Pending,
                Attempt = 0
            });
            queued++;
        }
        if (queued > 0) await _db.SaveChangesAsync(ct);
        return queued;
    }

    private static WebhookEndpointDto MapToDto(WebhookEndpoint w) => new(
        w.Id,
        w.ApplicationId,
        w.Url,
        w.Events,
        w.Status.ToString().ToUpperInvariant(),
        w.CreatedAtUtc
    );
}

public class ApiUsageService : IApiUsageService
{
    private readonly IApplicationDbContext _db;

    public ApiUsageService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task LogUsageAsync(ApiUsageEvent usageEvent, CancellationToken ct = default)
    {
        _db.ApiUsageEvents.Add(usageEvent);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<DeveloperAnalyticsDto> GetAnalyticsAsync(Guid userId, string period, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null)
        {
            return new DeveloperAnalyticsDto(0, 0, 0, new(), new(), 100000, 100000);
        }

        var appIds = await _db.DeveloperApplications
            .Where(a => a.DeveloperAccountId == account.Id)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var days = period.ToLowerInvariant() switch
        {
            "90d" => 90,
            "30d" => 30,
            _ => 7
        };

        var cutoff = DateTime.UtcNow.AddDays(-days);
        var events = await _db.ApiUsageEvents
            .AsNoTracking()
            .Where(e => appIds.Contains(e.ApplicationId) && e.TimestampUtc >= cutoff)
            .ToListAsync(ct);

        var total = events.Count;
        var errors = events.Count(e => e.StatusCode >= 400);
        var avgLatency = total > 0 ? events.Average(e => e.ResponseTimeMs) : 0;

        var statusCodes = events
            .GroupBy(e => e.StatusCode)
            .ToDictionary(g => g.Key, g => g.Count());

        var topEndpoints = events
            .GroupBy(e => e.Endpoint)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .ToDictionary(g => g.Key, g => g.Count());

        var limit = 100000L;
        var remaining = Math.Max(0, limit - total);

        return new DeveloperAnalyticsDto(total, errors, Math.Round(avgLatency, 2), statusCodes, topEndpoints, limit, remaining);
    }

    public async Task<DeveloperUsageDto> GetUsageSummaryAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null)
        {
            return new DeveloperUsageDto(0, 100000, 0, 1073741824, 0, 120, 0, 5000);
        }

        var startOfMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var appIds = await _db.DeveloperApplications
            .Where(a => a.DeveloperAccountId == account.Id)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var requestCount = await _db.ApiUsageEvents
            .CountAsync(e => appIds.Contains(e.ApplicationId) && e.TimestampUtc >= startOfMonth, ct);

        var webhooksCount = await _db.WebhookDeliveries
            .Include(w => w.WebhookEndpoint)
            .CountAsync(w => appIds.Contains(w.WebhookEndpoint!.ApplicationId) && w.CreatedAtUtc >= startOfMonth, ct);

        return new DeveloperUsageDto(
            requestCount,
            100000,
            104857600, // 100MB used
            10737418240, // 10GB limit
            15, // 15 mins processing
            120, // 120 mins limit
            webhooksCount,
            5000 // 5k webhooks limit
        );
    }

    public async Task<List<DeveloperAuditLogDto>> GetAuditLogsAsync(Guid userId, CancellationToken ct = default)
    {
        var account = await _db.DeveloperAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account == null) return new List<DeveloperAuditLogDto>();

        var logs = await _db.DeveloperAuditLogs
            .AsNoTracking()
            .Where(l => l.DeveloperAccountId == account.Id)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(100)
            .ToListAsync(ct);

        return logs.Select(l => new DeveloperAuditLogDto(
            l.Id,
            l.DeveloperAccountId,
            l.ApplicationId,
            l.Action,
            l.Details,
            l.IpAddress,
            l.CreatedAtUtc
        )).ToList();
    }

    public async Task LogAuditAsync(Guid developerAccountId, Guid? appId, string action, string? details, string? ipAddress, CancellationToken ct = default)
    {
        _db.DeveloperAuditLogs.Add(new DeveloperAuditLog
        {
            DeveloperAccountId = developerAccountId,
            ApplicationId = appId,
            Action = action,
            Details = details,
            IpAddress = ipAddress
        });
        await _db.SaveChangesAsync(ct);
    }
}

public class PartnerService : IPartnerService
{
    private readonly IApplicationDbContext _db;
    private readonly ILogger<PartnerService> _logger;

    public PartnerService(IApplicationDbContext db, ILogger<PartnerService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PartnerApplicationDto> RequestPartnerAccessAsync(Guid userId, CreatePartnerApplicationRequest request, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications
            .Include(a => a.DeveloperAccount)
            .FirstOrDefaultAsync(a => a.Id == request.ApplicationId, ct);

        if (app == null || app.DeveloperAccount?.UserId != userId)
        {
            throw new KeyNotFoundException("Application not found.");
        }

        var partnerApp = new PartnerApplication
        {
            ApplicationId = app.Id,
            RequestedScopes = request.RequestedScopes,
            BusinessReason = request.BusinessReason,
            Status = PartnerStatus.Pending
        };

        _db.PartnerApplications.Add(partnerApp);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Partner access requested for application {AppId}", app.Id);
        return new PartnerApplicationDto(partnerApp.Id, partnerApp.ApplicationId, app.Name, partnerApp.RequestedScopes, partnerApp.BusinessReason, partnerApp.Status.ToString().ToUpperInvariant(), null, null, partnerApp.CreatedAtUtc);
    }

    public async Task<List<PartnerApplicationDto>> GetPendingPartnerApplicationsAsync(CancellationToken ct = default)
    {
        var list = await _db.PartnerApplications
            .AsNoTracking()
            .Include(p => p.Application)
            .Where(p => p.Status == PartnerStatus.Pending)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(ct);

        return list.Select(p => new PartnerApplicationDto(
            p.Id,
            p.ApplicationId,
            p.Application?.Name ?? "App",
            p.RequestedScopes,
            p.BusinessReason,
            p.Status.ToString().ToUpperInvariant(),
            p.ReviewedBy,
            p.ReviewedAtUtc,
            p.CreatedAtUtc
        )).ToList();
    }

    public async Task<PartnerApplicationDto> ReviewPartnerApplicationAsync(Guid partnerAppId, Guid adminUserId, ReviewPartnerApplicationRequest request, CancellationToken ct = default)
    {
        var partnerApp = await _db.PartnerApplications
            .Include(p => p.Application)
            .FirstOrDefaultAsync(p => p.Id == partnerAppId, ct);

        if (partnerApp == null) throw new KeyNotFoundException("Partner application not found.");

        partnerApp.Status = request.Approved ? PartnerStatus.Approved : PartnerStatus.Rejected;
        partnerApp.ReviewedBy = adminUserId;
        partnerApp.ReviewedAtUtc = DateTime.UtcNow;

        if (request.Approved && partnerApp.Application != null)
        {
            partnerApp.Application.Classification = AppClassification.Partner;
            partnerApp.Application.RateLimitTier = RateLimitTier.Partner;
            partnerApp.Application.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Partner application {PartnerAppId} reviewed by admin {AdminId}: Approved={Approved}", partnerAppId, adminUserId, request.Approved);

        return new PartnerApplicationDto(
            partnerApp.Id,
            partnerApp.ApplicationId,
            partnerApp.Application?.Name ?? "App",
            partnerApp.RequestedScopes,
            partnerApp.BusinessReason,
            partnerApp.Status.ToString().ToUpperInvariant(),
            partnerApp.ReviewedBy,
            partnerApp.ReviewedAtUtc,
            partnerApp.CreatedAtUtc
        );
    }

    public async Task<bool> SuspendApplicationAsync(Guid appId, string reason, CancellationToken ct = default)
    {
        var app = await _db.DeveloperApplications
            .Include(a => a.ApiKeys)
            .Include(a => a.Tokens)
            .Include(a => a.WebhookEndpoints)
            .FirstOrDefaultAsync(a => a.Id == appId, ct);

        if (app == null) return false;

        app.Status = AppStatus.Suspended;
        app.UpdatedAtUtc = DateTime.UtcNow;

        // Revoke all API keys
        foreach (var k in app.ApiKeys)
        {
            k.Status = ApiKeyStatus.Revoked;
            k.UpdatedAtUtc = DateTime.UtcNow;
        }

        // Revoke all OAuth tokens
        foreach (var t in app.Tokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        // Disable all webhook endpoints
        foreach (var w in app.WebhookEndpoints)
        {
            w.Status = WebhookEndpointStatus.Disabled;
            w.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogWarning("Application {AppId} suspended by admin: {Reason}", appId, reason);
        return true;
    }
}

public class SandboxService : ISandboxService
{
    private readonly IApplicationDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;

    public SandboxService(IApplicationDbContext db, IPasswordHasher passwordHasher, ITokenService tokenService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
    }

    public async Task<SandboxTestUserResponse> CreateTestUserAsync(SandboxTestUserRequest request, CancellationToken ct = default)
    {
        var role = Enum.TryParse<UserRole>(request.Role, true, out var parsedRole) ? parsedRole : UserRole.User;
        var existing = await _db.Users.FirstOrDefaultAsync(u => u.Email == request.Email, ct);
        if (existing != null)
        {
            throw new InvalidOperationException("User with this email already exists in sandbox.");
        }

        var user = new User
        {
            Email = request.Email,
            DisplayName = request.DisplayName,
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            Role = role,
            Status = UserStatus.Active
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        var token = _tokenService.GenerateAccessToken(user);
        return new SandboxTestUserResponse(user.Id, user.Email, user.DisplayName, user.Role.ToString(), token);
    }
}

public class CreatorExportService : ICreatorExportService
{
    private readonly IApplicationDbContext _db;

    public CreatorExportService(IApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<CreatorExportDto> ExportCreatorDataAsync(Guid creatorUserId, CancellationToken ct = default)
    {
        var profile = await _db.CreatorProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == creatorUserId, ct);

        if (profile == null)
        {
            throw new KeyNotFoundException("Creator profile not found.");
        }

        var articles = await _db.Articles
            .AsNoTracking()
            .Where(a => a.AuthorId == creatorUserId)
            .Select(a => (object)new { a.Id, a.Title, a.Slug, a.Summary, a.PublishedAtUtc, a.Status })
            .ToListAsync(ct);

        var podcasts = await _db.Podcasts
            .AsNoTracking()
            .Where(p => p.CreatorId == profile.Id)
            .Select(p => (object)new { p.Id, p.Title, p.Slug, p.Description, p.SubscriberCount })
            .ToListAsync(ct);

        var podcastIds = await _db.Podcasts
            .Where(p => p.CreatorId == profile.Id)
            .Select(p => p.Id)
            .ToListAsync(ct);

        var episodes = await _db.PodcastEpisodes
            .AsNoTracking()
            .Where(e => podcastIds.Contains(e.PodcastId))
            .Select(e => (object)new { e.Id, e.PodcastId, e.Title, e.EpisodeNumber, e.DurationSeconds, e.PlayCount })
            .ToListAsync(ct);

        var audioTracks = await _db.AudioTracks
            .AsNoTracking()
            .Where(t => t.CreatorId == profile.Id)
            .Select(t => (object)new { t.Id, t.Title, t.DurationSeconds, t.PlayCount })
            .ToListAsync(ct);

        var playlists = await _db.Playlists
            .AsNoTracking()
            .Where(pl => pl.UserId == creatorUserId)
            .Select(pl => (object)new { pl.Id, pl.Title, pl.IsPublic })
            .ToListAsync(ct);

        var summary = new
        {
            totalArticles = articles.Count,
            totalPodcasts = podcasts.Count,
            totalEpisodes = episodes.Count,
            totalAudioTracks = audioTracks.Count,
            exportedAtUtc = DateTime.UtcNow
        };

        return new CreatorExportDto(
            profile.Id,
            profile.DisplayName,
            profile.Handle,
            profile.Bio,
            profile.FollowerCount,
            articles,
            podcasts,
            episodes,
            audioTracks,
            playlists,
            summary
        );
    }
}
