using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace ArabicDiraco.Infrastructure.Persistence;

public static class DatabaseBootstrap
{
    /// <summary>
    /// Creates Arabic Diraco tables when they are missing. <see cref="DatabaseFacade.EnsureCreated"/> is skipped
    /// when the Postgres database already contains other schemas (for example Neon Auth).
    /// </summary>
    public static void EnsureSchema(ArabicDiracoDbContext db)
    {
        if (!db.Database.CanConnect())
            return;

        if (HasUsersTable(db))
        {
            SiteContentBootstrap.EnsureTables(db);
            return;
        }

        db.GetService<IRelationalDatabaseCreator>().CreateTables();
    }

    public static async Task EnsureSchemaAsync(ArabicDiracoDbContext db, CancellationToken ct = default)
    {
        if (!await db.Database.CanConnectAsync(ct))
            return;

        if (HasUsersTable(db))
        {
            SiteContentBootstrap.EnsureTables(db);
            return;
        }

        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(ct);
    }

    public static bool HasUsersTable(ArabicDiracoDbContext db)
    {
        try
        {
            _ = db.Users.Any();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
