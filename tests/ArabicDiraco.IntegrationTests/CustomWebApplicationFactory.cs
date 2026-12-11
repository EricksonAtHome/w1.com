using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ArabicDiraco.Infrastructure.Persistence;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// Runs the API in memory. Tests use the in-memory database, or a fresh PostgreSQL database when the
/// <c>ARABICDIRACO_TEST_POSTGRES</c> environment variable holds a connection string to a server where the user may
/// create databases (the database is dropped afterwards).
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"ARABICDIRACO_TestDb_{Guid.NewGuid():N}";
    private static readonly string? PostgresServer = Environment.GetEnvironmentVariable("ARABICDIRACO_TEST_POSTGRES");
    private string? _postgresConnection;

    private string? PostgresConnection()
    {
        if (string.IsNullOrWhiteSpace(PostgresServer)) return null;
        if (_postgresConnection is not null) return _postgresConnection;
        var database = _dbName.ToLowerInvariant();
        using (var connection = new NpgsqlConnection(PostgresServer))
        {
            connection.Open();
            using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", connection);
            create.ExecuteNonQuery();
        }
        return _postgresConnection = new NpgsqlConnectionStringBuilder(PostgresServer) { Database = database, Pooling = false }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var postgres = PostgresConnection();

        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = postgres ?? $"InMemory:{_dbName}",
                ["ConnectionStrings:Redis"] = "none",
                ["Jwt:Secret"] = "ARABICDIRACO_Production_Super_Secure_Secret_Key_At_Least_32_Bytes_Long_2025!",
                ["Jwt:Issuer"] = "https://diraco.com",
                ["Jwt:Audience"] = "https://diraco.com",
                ["Jwt:AccessTokenMinutes"] = "15"
            });
        });

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<ArabicDiracoDbContext>));
            if (descriptor != null)
                services.Remove(descriptor);

            services.AddDbContext<ArabicDiracoDbContext>(options =>
            {
                if (postgres is not null) options.UseNpgsql(postgres);
                else options.UseInMemoryDatabase(_dbName);
            });
        });

        builder.UseEnvironment("Testing");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || _postgresConnection is null) return;
        try
        {
            using var connection = new NpgsqlConnection(PostgresServer);
            connection.Open();
            using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_dbName.ToLowerInvariant()}\" WITH (FORCE)", connection);
            drop.ExecuteNonQuery();
        }
        catch (NpgsqlException)
        {
            // Leaving a test database behind is not a test failure.
        }
    }
}
