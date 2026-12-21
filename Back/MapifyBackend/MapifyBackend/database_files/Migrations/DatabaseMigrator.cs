using Dapper;
using Microsoft.Data.Sqlite;

namespace MapifyBackend.database_files.Migrations;

/// <summary>
/// Applies the ordered, non-destructive SQLite migrations inside the caller's transaction.
/// </summary>
public static class DatabaseMigrator
{
    private static readonly IReadOnlyList<Migration> Migrations =
    [
        new(1, "add_bombsite_columns", AddBombsiteColumns),
        new(2, "add_explicit_strategy_sides", AddStrategySides)
    ];

    public static void ApplyPending(SqliteConnection connection, SqliteTransaction transaction)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                applied_at TEXT NOT NULL
            );
            """,
            transaction: transaction);

        var appliedVersions = connection.Query<int>(
            "SELECT version FROM schema_migrations",
            transaction: transaction).ToHashSet();

        foreach (Migration migration in Migrations.OrderBy(m => m.Version))
        {
            if (appliedVersions.Contains(migration.Version))
                continue;

            migration.Apply(connection, transaction);
            connection.Execute(
                """
                INSERT INTO schema_migrations (version, name, applied_at)
                VALUES (@version, @name, @appliedAt);
                """,
                new
                {
                    version = migration.Version,
                    name = migration.Name,
                    appliedAt = DateTimeOffset.UtcNow.ToString("O")
                },
                transaction: transaction);

            Console.WriteLine($"Migration {migration.Version} applied: {migration.Name}.");
        }
    }

    private static void AddBombsiteColumns(SqliteConnection connection, SqliteTransaction transaction)
    {
        EnsureColumn(connection, transaction, "strats", "bombsite_id",
            "bombsite_id INT REFERENCES bombsites(id)");
        EnsureColumn(connection, transaction, "pending_strat_submissions", "bombsite_id",
            "bombsite_id INT REFERENCES bombsites(id)");
    }

    private static void AddStrategySides(SqliteConnection connection, SqliteTransaction transaction)
    {
        EnsureColumn(connection, transaction, "strats", "side",
            "side TEXT NULL CHECK(side IN ('Attack', 'Defense'))");
        EnsureColumn(connection, transaction, "pending_strat_submissions", "side",
            "side TEXT NULL CHECK(side IN ('Attack', 'Defense'))");

        BackfillConsistentLegacySides(connection, transaction, "strats", "strat_id",
            "strat_categories", "strat_operators");
        BackfillConsistentLegacySides(connection, transaction, "pending_strat_submissions", "submission_id",
            "pending_strat_submission_categories", "pending_strat_submission_operators");
    }

    private static void BackfillConsistentLegacySides(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string strategyTable,
        string strategyKey,
        string categoryTable,
        string operatorTable)
    {
        connection.Execute(
            $"""
            UPDATE {strategyTable}
            SET side = (
                SELECT related.side
                FROM (
                    SELECT c.side FROM {categoryTable} sc
                    JOIN categories c ON c.id = sc.category_id
                    WHERE sc.{strategyKey} = {strategyTable}.id
                    UNION ALL
                    SELECT o.side FROM {operatorTable} so
                    JOIN operators o ON o.id = so.operator_id
                    WHERE so.{strategyKey} = {strategyTable}.id
                ) related
                GROUP BY related.side
                HAVING COUNT(DISTINCT related.side) = 1
                   AND COUNT(*) = (SELECT COUNT(*) FROM (
                       SELECT c.side FROM {categoryTable} sc
                       JOIN categories c ON c.id = sc.category_id
                       WHERE sc.{strategyKey} = {strategyTable}.id
                       UNION ALL
                       SELECT o.side FROM {operatorTable} so
                       JOIN operators o ON o.id = so.operator_id
                       WHERE so.{strategyKey} = {strategyTable}.id
                   ) all_related)
                LIMIT 1
            )
            WHERE side IS NULL;
            """,
            transaction: transaction);
    }

    internal static void EnsureColumn(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        string column,
        string columnDefinition)
    {
        bool exists = connection.Query<string>(
                $"SELECT name FROM pragma_table_info('{table}')",
                transaction: transaction)
            .Contains(column, StringComparer.OrdinalIgnoreCase);

        if (!exists)
        {
            connection.Execute(
                $"ALTER TABLE {table} ADD COLUMN {columnDefinition}",
                transaction: transaction);
        }
    }

    private sealed record Migration(
        int Version,
        string Name,
        Action<SqliteConnection, SqliteTransaction> Apply);
}
