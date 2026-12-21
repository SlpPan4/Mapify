using Microsoft.Data.Sqlite;
using Dapper;
using MapifyBackend.database_files.Migrations;
using MapifyBackend.Media;

namespace MapifyBackend.database_files;

public class DatabaseInitializer
{
    private static readonly string[] DefaultBombsiteNames = ["Site A", "Site B", "Site C", "Site D", "All"];

    public static void EnsureDatabaseCreated(
        string connectionString,
        bool includeDemo,
        string? mediaRoot = null,
        string? defaultsRoot = null)
    {
        try
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            connection.Execute("PRAGMA FOREIGN_KEYS = ON;");
            // Initialization can run concurrently (integration tests):
            // busy_timeout makes a concurrent initializer wait, and the transaction
            // prevents it from seeing a half-applied schema (a race = FOREIGN KEY constraint failed)
            connection.Execute("PRAGMA busy_timeout = 10000;");

            using var transaction = connection.BeginTransaction();
            ExecuteScript(connection, transaction, "mainschema.sql");
            DatabaseMigrator.ApplyPending(connection, transaction);
            Console.WriteLine("Database schema ensured.");

            ExecuteScript(connection, transaction, "reference_data.sql");
            SeedBombsites(connection, transaction);
            Console.WriteLine("Reference data seed completed.");

            if (mediaRoot is not null)
            {
                DefaultAssetImporter.Import(
                    connection,
                    transaction,
                    mediaRoot,
                    defaultsRoot ?? Path.Combine(AppContext.BaseDirectory, "Assets", "Defaults"));
                Console.WriteLine("Default media import completed.");
            }

            if (includeDemo)
            {
                ExecuteScript(connection, transaction, "demo_data.sql");
                Console.WriteLine("Demo data seed completed.");
            }
            else
            {
                Console.WriteLine("Demo data seed skipped.");
            }

            transaction.Commit();
            Console.WriteLine("Database initialization completed.");
        }
        catch (Exception e)
        {
            // Do not "fix" the database by deleting the file: on a broken schema we fail
            // fast with the full stack trace, and the data stays in place for investigation.
            Console.WriteLine($"Database initialization failed: {e}");
            throw;
        }
    }

    private static void ExecuteScript(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "database_files", fileName);
        string script = File.ReadAllText(path);
        using var command = new SqliteCommand(script, connection, transaction);
        command.ExecuteNonQuery();
    }


    // Every map gets the default bombsites; INSERT OR IGNORE keeps this idempotent.
    private static void SeedBombsites(SqliteConnection connection, SqliteTransaction transaction)
    {
        var mapIds = connection.Query<int>("SELECT id FROM maps", transaction: transaction).ToList();

        foreach (int mapId in mapIds)
        {
            foreach (string name in DefaultBombsiteNames)
            {
                connection.Execute(
                    "INSERT OR IGNORE INTO bombsites (map_id, name) VALUES (@mapId, @name)",
                    new { mapId, name },
                    transaction: transaction);
            }
        }
    }
}
