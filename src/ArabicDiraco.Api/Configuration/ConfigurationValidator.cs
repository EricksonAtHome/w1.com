using ArabicDiraco.Application.Common;

namespace ArabicDiraco.Api.Configuration;

public static class ConfigurationValidator
{
    public static void ValidateProductionConfiguration(
        IConfiguration configuration,
        IHostEnvironment environment,
        Serilog.ILogger logger)
    {
        if (!environment.IsProduction())
        {
            logger.Information("Non-production environment ({Env}) detected. Skipping strict production validation.", environment.EnvironmentName);
            return;
        }

        logger.Information("Validating mandatory production configuration...");
        var errors = new List<string>();

        // 1. Database
        var dbConn = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(dbConn) || dbConn.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Production requires a valid relational PostgreSQL connection string (DefaultConnection).");
        }

        // 2. JWT Secret
        var jwtSecret = configuration["Jwt:Secret"];
        if (string.IsNullOrWhiteSpace(jwtSecret) ||
            jwtSecret.Length < 32 ||
            jwtSecret.Contains("SuperSecret", StringComparison.OrdinalIgnoreCase) ||
            jwtSecret.Contains("DevSecret", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Production requires a cryptographically secure JWT secret of at least 32 characters, not using default/placeholder keys.");
        }

        // 3. Storage
        var storageProvider = configuration["Storage:Provider"] ?? "Local";
        if (storageProvider.Equals("S3", StringComparison.OrdinalIgnoreCase))
        {
            var bucket = configuration["Storage:Bucket"];
            var accessKey = configuration["Storage:AccessKey"];
            var secretKey = configuration["Storage:SecretKey"];
            if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(accessKey) || string.IsNullOrWhiteSpace(secretKey))
            {
                errors.Add("S3 Storage provider in Production requires Bucket, AccessKey, and SecretKey.");
            }
        }

        // 4. Payments (only validated if PaymentsEnabled = true)
        var paymentsEnabled = !bool.TryParse(configuration["FeatureFlags:PaymentsEnabled"], out var pEnabled) || pEnabled;
        if (paymentsEnabled)
        {
            var paymentProvider = configuration["Payment:Provider"] ?? "Simulated";
            if (!paymentProvider.Equals("Simulated", StringComparison.OrdinalIgnoreCase))
            {
                var secKey = configuration["Payment:SecretKey"];
                if (string.IsNullOrWhiteSpace(secKey))
                {
                    errors.Add($"Payment provider '{paymentProvider}' enabled in Production requires Payment:SecretKey.");
                }
            }
        }

        if (errors.Count > 0)
        {
            var combinedErrors = string.Join("; ", errors);
            logger.Fatal("CRITICAL PRODUCTION CONFIGURATION ERROR: {Errors}", combinedErrors);
            throw new InvalidOperationException($"Production configuration validation failed: {combinedErrors}");
        }

        logger.Information("Production configuration validated successfully.");
    }
}
