using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArabicDiraco.Infrastructure.Persistence;

/// <summary>
/// Adds the website-content tables (Sites, SitePages, SiteEntries) to a PostgreSQL database
/// that was created before they existed. Arabic Diraco has no migrations: <see cref="DatabaseBootstrap"/>
/// only creates the full schema on an empty database, so existing installs get these tables here.
/// The statements come from EF Core's own create script, made idempotent with IF NOT EXISTS.
/// Nothing else in the database is touched.
/// </summary>
public static class SiteContentBootstrap
{
    private static readonly string[] Tables = { "Sites", "SitePages", "SiteEntries" };

    public static void EnsureTables(ArabicDiracoDbContext db, ILogger? logger = null)
    {
        logger ??= NullLogger.Instance;
        if (!db.Database.IsRelational() || !string.Equals(db.Database.ProviderName, "Npgsql.EntityFrameworkCore.PostgreSQL", StringComparison.Ordinal))
            return;

        try
        {
            foreach (var statement in BuildStatements(db.Database.GenerateCreateScript()))
                db.Database.ExecuteSqlRaw(statement);
            foreach (var statement in ColumnStatements)
                db.Database.ExecuteSqlRaw(statement);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not create the website content tables.");
        }
    }

    /// <summary>Columns added after the website tables first shipped, for tables that already exist.</summary>
    public static readonly string[] ColumnStatements = Tables
        .Select(t => $"ALTER TABLE \"{t}\" ADD COLUMN IF NOT EXISTS \"TranslationsJson\" text NOT NULL DEFAULT '{{}}';")
        .ToArray();

    /// <summary>Picks the CREATE TABLE / CREATE INDEX statements for the website tables, in script order.</summary>
    public static List<string> BuildStatements(string createScript) => BuildStatements(createScript, Tables);

    /// <summary>Picks the CREATE TABLE / CREATE INDEX statements for the given tables, made idempotent, in script order.</summary>
    public static List<string> BuildStatements(string createScript, IReadOnlyCollection<string> tables)
    {
        var result = new List<string>();
        foreach (var raw in createScript.Split(';'))
        {
            var statement = raw.Trim();
            if (statement.Length == 0) continue;

            var table = tables.FirstOrDefault(t =>
                statement.StartsWith($"CREATE TABLE \"{t}\"", StringComparison.Ordinal) ||
                (statement.Contains("INDEX", StringComparison.Ordinal) && statement.Contains($" ON \"{t}\"", StringComparison.Ordinal)));
            if (table is null) continue;

            statement = statement
                .Replace("CREATE TABLE \"", "CREATE TABLE IF NOT EXISTS \"", StringComparison.Ordinal)
                .Replace("CREATE UNIQUE INDEX \"", "CREATE UNIQUE INDEX IF NOT EXISTS \"", StringComparison.Ordinal)
                .Replace("CREATE INDEX \"", "CREATE INDEX IF NOT EXISTS \"", StringComparison.Ordinal);
            result.Add(statement + ";");
        }
        return result;
    }
}
