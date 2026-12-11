using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Services;

public class EnvironmentSecretProvider : ISecretProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EnvironmentSecretProvider> _logger;

    public EnvironmentSecretProvider(IConfiguration configuration, ILogger<EnvironmentSecretProvider> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public Task<string?> GetSecretAsync(string secretName, CancellationToken ct = default)
    {
        // 1. Check exact environment variable
        var envVal = Environment.GetEnvironmentVariable(secretName);
        if (!string.IsNullOrEmpty(envVal))
            return Task.FromResult<string?>(envVal);

        // 2. Check normalized environment variable (e.g. JWT_SECRET or Jwt__Secret)
        var normalizedKey = secretName.Replace(":", "__").Replace("-", "_").ToUpperInvariant();
        envVal = Environment.GetEnvironmentVariable(normalizedKey);
        if (!string.IsNullOrEmpty(envVal))
            return Task.FromResult<string?>(envVal);

        // 3. Check application configuration
        var configVal = _configuration[secretName];
        if (!string.IsNullOrEmpty(configVal))
            return Task.FromResult<string?>(configVal);

        return Task.FromResult<string?>(null);
    }

    public async Task<T?> GetSecretAsync<T>(string secretName, CancellationToken ct = default)
    {
        var raw = await GetSecretAsync(secretName, ct);
        if (string.IsNullOrEmpty(raw))
            return default;

        if (typeof(T) == typeof(string))
            return (T)(object)raw;

        try
        {
            return JsonSerializer.Deserialize<T>(raw);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deserialize secret {SecretName} to type {TargetType}", secretName, typeof(T).Name);
            return default;
        }
    }
}
