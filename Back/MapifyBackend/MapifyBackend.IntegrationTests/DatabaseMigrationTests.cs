using Dapper;
using MapifyBackend.database_files;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MapifyBackend.IntegrationTests;

public class DatabaseMigrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"mapify_migrations_{Guid.NewGuid()}");
    private string ConnectionString => $"Data Source={Path.Combine(_directory, "database.db")}";

    public DatabaseMigrationTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public async Task EmptyDatabase_AppliesMigrationsAndExpectedSchema()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal([1, 2, 3, 4, 5], await AppliedVersions());
        Assert.Equal(
            ["id", "name", "video_url", "map_id", "description", "bombsite_id", "side", "sketch_json", "start_sec", "end_sec"],
            await Columns("strats"));
        Assert.Equal(
            ["id", "name", "video_url", "map_id", "description", "bombsite_id", "side", "sketch_json", "start_sec", "end_sec", "submitted_at"],
            await Columns("pending_strat_submissions"));
    }

    [Fact]
    public async Task ExistingDatabaseWithBombsiteColumns_DoesNotFailOrDuplicateThem()
    {
        CreateLegacyDatabase(removeBombsiteColumns: false);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal([1, 2, 3, 4, 5], await AppliedVersions());
        Assert.Equal(1, await Scalar<int>(
            "SELECT COUNT(*) FROM pragma_table_info('strats') WHERE name = 'bombsite_id'"));
        Assert.Equal(1, await Scalar<int>(
            "SELECT COUNT(*) FROM pragma_table_info('pending_strat_submissions') WHERE name = 'bombsite_id'"));
    }

    [Fact]
    public async Task OlderDatabaseWithoutBombsiteColumns_IsUpgraded()
    {
        CreateLegacyDatabase(removeBombsiteColumns: true);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal([1, 2, 3, 4, 5], await AppliedVersions());
        Assert.Contains("bombsite_id", await Columns("strats"));
        Assert.Contains("bombsite_id", await Columns("pending_strat_submissions"));
    }

    [Fact]
    public async Task RepeatedInitialization_RecordsEachMigrationOnce()
    {
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);
        DateTime firstAppliedAt = await Scalar<DateTime>(
            "SELECT applied_at FROM schema_migrations WHERE version = 1");

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal([1, 2, 3, 4, 5], await AppliedVersions());
        Assert.Equal(firstAppliedAt, await Scalar<DateTime>(
            "SELECT applied_at FROM schema_migrations WHERE version = 1"));
    }

    [Fact]
    public async Task Upgrade_PreservesExistingRows()
    {
        CreateLegacyDatabase(removeBombsiteColumns: false);
        await using (var db = OpenConnection())
        {
            await db.ExecuteAsync("INSERT INTO maps (id, name) VALUES (1, 'Oregon')");
            await db.ExecuteAsync(
                """
                INSERT INTO strats (id, name, video_url, map_id, description, bombsite_id)
                VALUES (42, 'Existing strategy', 'https://example.com', 1, 'Keep me', NULL);
                """);
        }

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal("Existing strategy", await Scalar<string>(
            "SELECT name FROM strats WHERE id = 42"));
        Assert.Equal("Keep me", await Scalar<string>(
            "SELECT description FROM strats WHERE id = 42"));
        Assert.Null(await Scalar<double?>("SELECT start_sec FROM strats WHERE id = 42"));
        Assert.Null(await Scalar<double?>("SELECT end_sec FROM strats WHERE id = 42"));
    }

    [Fact]
    public async Task Version4Database_UpgradeAddsNullTimecodesAndPreservesPendingRows()
    {
        CreateLegacyDatabase(removeBombsiteColumns: false);
        await using (var db = OpenConnection())
        {
            await db.ExecuteAsync(
                """
                CREATE TABLE schema_migrations (version INTEGER PRIMARY KEY, name TEXT NOT NULL, applied_at TEXT NOT NULL);
                INSERT INTO schema_migrations (version, name, applied_at) VALUES
                    (1, 'add_bombsite_columns', CURRENT_TIMESTAMP),
                    (2, 'add_explicit_strategy_sides', CURRENT_TIMESTAMP),
                    (3, 'add_media_assets_and_map_layouts', CURRENT_TIMESTAMP),
                    (4, 'add_versioned_strategy_sketches', CURRENT_TIMESTAMP);
                INSERT INTO maps (id, name) VALUES (1, 'Oregon');
                INSERT INTO strats (id, name, video_url, map_id, description)
                VALUES (42, 'Existing strategy', 'https://example.com/shared', 1, 'Keep me');
                INSERT INTO pending_strat_submissions (id, name, video_url, map_id, description)
                VALUES (7, 'Existing pending', '', 1, 'Keep pending');
                """);
        }

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal([1, 2, 3, 4, 5], await AppliedVersions());
        Assert.Equal("Existing strategy", await Scalar<string>("SELECT name FROM strats WHERE id = 42"));
        Assert.Equal("https://example.com/shared", await Scalar<string>("SELECT video_url FROM strats WHERE id = 42"));
        Assert.Equal("Keep pending", await Scalar<string>("SELECT description FROM pending_strat_submissions WHERE id = 7"));
        Assert.Equal(0, await Scalar<int>(
            "SELECT COUNT(*) FROM strats WHERE id = 42 AND (start_sec IS NOT NULL OR end_sec IS NOT NULL)"));
        Assert.Equal(0, await Scalar<int>(
            "SELECT COUNT(*) FROM pending_strat_submissions WHERE id = 7 AND (start_sec IS NOT NULL OR end_sec IS NOT NULL)"));
    }

    [Fact]
    public async Task SideMigration_BackfillsConsistentRelationsAndLeavesUnknownSidesNull()
    {
        CreateLegacyDatabase(removeBombsiteColumns: false);
        await using (var db = OpenConnection())
        {
            await db.ExecuteAsync("ALTER TABLE strats DROP COLUMN side");
            await db.ExecuteAsync(
                """
                CREATE TABLE schema_migrations (version INTEGER PRIMARY KEY, name TEXT NOT NULL, applied_at TEXT NOT NULL);
                INSERT INTO schema_migrations (version, name, applied_at) VALUES (1, 'add_bombsite_columns', CURRENT_TIMESTAMP);
                """);
            await db.ExecuteAsync("INSERT INTO maps (id, name) VALUES (1, 'Oregon')");
            await db.ExecuteAsync(
                """
                INSERT INTO operators (id, name, side) VALUES (1, 'Ash', 'Attack'), (5, 'Doc', 'Defense');
                INSERT INTO categories (id, name, side) VALUES (1, 'Rush', 'Attack'), (5, 'Hold', 'Defense');
                INSERT INTO strats (id, name, video_url, map_id) VALUES
                    (1, 'Consistent', 'https://example.com/1', 1),
                    (2, 'Unknown', 'https://example.com/2', 1),
                    (3, 'Mixed', 'https://example.com/3', 1);
                INSERT INTO strat_categories (strat_id, category_id) VALUES (1, 1), (3, 1), (3, 5);
                INSERT INTO strat_operators (strat_id, operator_id) VALUES (1, 1);
                """);
        }

        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        Assert.Equal("Attack", await Scalar<string>("SELECT side FROM strats WHERE id = 1"));
        Assert.Null(await Scalar<string?>("SELECT side FROM strats WHERE id = 2"));
        Assert.Null(await Scalar<string?>("SELECT side FROM strats WHERE id = 3"));
    }

    [Fact]
    public async Task EmptyAndUpgradedDatabases_HaveTheSameFinalSchema()
    {
        CreateLegacyDatabase(removeBombsiteColumns: true);
        DatabaseInitializer.EnsureDatabaseCreated(ConnectionString, includeDemo: false);

        string freshConnectionString = $"Data Source={Path.Combine(_directory, "fresh.db")}";
        DatabaseInitializer.EnsureDatabaseCreated(freshConnectionString, includeDemo: false);

        Assert.Equal(
            await SchemaSignature(freshConnectionString),
            await SchemaSignature(ConnectionString));
    }

    private void CreateLegacyDatabase(bool removeBombsiteColumns)
    {
        string script = File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "database_files", "mainschema.sql")).Replace("\r\n", "\n");
        if (removeBombsiteColumns)
        {
            script = script
                .Replace("    bombsite_id INT NULL,\n", string.Empty)
                .Replace(",\n    FOREIGN KEY (bombsite_id) REFERENCES bombsites(id)", string.Empty);
        }

        script = script
            .Replace("    start_sec REAL NULL,\n", string.Empty)
            .Replace("    end_sec REAL NULL,\n", string.Empty);

        using var db = OpenConnection();
        db.Execute(script);
        db.Execute("DROP TABLE schema_migrations");
    }

    private SqliteConnection OpenConnection()
    {
        var db = new SqliteConnection(ConnectionString);
        db.Open();
        return db;
    }

    private async Task<List<int>> AppliedVersions()
    {
        await using var db = OpenConnection();
        return (await db.QueryAsync<int>(
            "SELECT version FROM schema_migrations ORDER BY version")).ToList();
    }

    private async Task<List<string>> Columns(string table)
    {
        await using var db = OpenConnection();
        return (await db.QueryAsync<string>(
            $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid")).ToList();
    }

    private async Task<T> Scalar<T>(string sql)
    {
        await using var db = OpenConnection();
        return (await db.ExecuteScalarAsync<T>(sql))!;
    }

    private static async Task<List<string>> SchemaSignature(string connectionString)
    {
        await using var db = new SqliteConnection(connectionString);
        var tables = (await db.QueryAsync<string>(
            """
            SELECT name FROM sqlite_master
            WHERE type = 'table' AND name NOT LIKE 'sqlite_%'
            ORDER BY name;
            """)).ToList();
        var signature = new List<string>();
        foreach (string table in tables)
        {
            var columns = await db.QueryAsync(
                $"SELECT name, type, [notnull], dflt_value, pk FROM pragma_table_info('{table}') ORDER BY name");
            signature.AddRange(columns.Select(column =>
                $"{table}:{column.name}:{column.type}:{column.notnull}:{column.dflt_value}:{column.pk}"));
        }
        return signature;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }
}
