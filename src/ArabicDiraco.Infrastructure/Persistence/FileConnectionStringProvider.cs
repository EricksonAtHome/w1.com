using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ArabicDiraco.Application.Interfaces;

namespace ArabicDiraco.Infrastructure.Persistence;

public sealed class FileConnectionStringProvider : IConnectionStringProvider
{
    private readonly string _fallback;
    private readonly string _filePath;
    private readonly object _gate = new();
    private string? _override;

    public FileConnectionStringProvider(IConfiguration configuration)
    {
        _fallback = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
        var dataDir = Path.Combine(AppContext.BaseDirectory, "App_Data");
        Directory.CreateDirectory(dataDir);
        _filePath = Path.Combine(dataDir, "cms-install.json");
        _override = ReadFile();
    }

    public string? GetConnectionString()
    {
        lock (_gate)
        {
            var raw = _override;
            if (string.IsNullOrWhiteSpace(raw))
                raw = _fallback;
            if (string.IsNullOrWhiteSpace(raw) || raw.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
                return raw;
            return Normalize(raw);
        }
    }

    public void SaveConnectionString(string connectionString)
    {
        var normalized = Normalize(connectionString);
        lock (_gate)
        {
            _override = normalized;
            var json = JsonSerializer.Serialize(new { connectionString = normalized });
            File.WriteAllText(_filePath, json);
        }
    }

    public string Normalize(string connectionString)
    {
        var raw = connectionString.Trim();
        if (raw.Length == 0)
            return raw;

        if (!raw.StartsWith("postgres", StringComparison.OrdinalIgnoreCase))
            return AppendNeonOptions(raw);

        var httpLike = raw
            .Replace("postgresql://", "http://", StringComparison.OrdinalIgnoreCase)
            .Replace("postgres://", "http://", StringComparison.OrdinalIgnoreCase);

        if (!Uri.TryCreate(httpLike, UriKind.Absolute, out var uri))
            return AppendNeonOptions(raw);

        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
        var database = uri.AbsolutePath.Trim('/');
        var port = uri.IsDefaultPort ? 5432 : uri.Port;
        var query = uri.Query ?? string.Empty;
        var host = uri.Host.Replace("-pooler.", ".", StringComparison.OrdinalIgnoreCase);
        var requiresSsl = query.Contains("sslmode=require", StringComparison.OrdinalIgnoreCase)
                          || uri.Host.Contains("neon.tech", StringComparison.OrdinalIgnoreCase);

        var builder = $"Host={host};Port={port};Database={database};Username={username};Password={password}";
        if (requiresSsl)
            builder += ";SSL Mode=Require;Trust Server Certificate=true";

        return AppendNeonOptions(builder);
    }

    private static string AppendNeonOptions(string value)
    {
        var isNeon = value.Contains("neon.tech", StringComparison.OrdinalIgnoreCase)
                     || value.Contains("-pooler", StringComparison.OrdinalIgnoreCase);
        if (!isNeon)
            return value;

        var result = value.Replace("-pooler.", ".", StringComparison.OrdinalIgnoreCase);
        if (!result.Contains("SSL Mode", StringComparison.OrdinalIgnoreCase)
            && !result.Contains("SslMode", StringComparison.OrdinalIgnoreCase))
            result += ";SSL Mode=Require";
        if (!result.Contains("Trust Server Certificate", StringComparison.OrdinalIgnoreCase))
            result += ";Trust Server Certificate=true";
        if (!result.Contains("No Reset On Close", StringComparison.OrdinalIgnoreCase))
            result += ";No Reset On Close=true";
        return result;
    }

    private string? ReadFile()
    {
        try
        {
            if (!File.Exists(_filePath))
                return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(_filePath));
            return doc.RootElement.TryGetProperty("connectionString", out var value)
                ? value.GetString()
                : null;
        }
        catch
        {
            return null;
        }
    }
}
