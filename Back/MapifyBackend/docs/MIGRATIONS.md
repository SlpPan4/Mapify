# SQLite migration guide

Mapify uses Dapper and `Microsoft.Data.Sqlite`. It does not use an ORM migration framework. Schema initialization is ordered, transactional, and non-destructive.

## Files and initialization order

- `MapifyBackend/database_files/mainschema.sql` is the canonical schema for a new database. It contains DDL only and uses `CREATE ... IF NOT EXISTS` for compatibility with existing installations.
- `MapifyBackend/database_files/Migrations/DatabaseMigrator.cs` contains the ordered upgrade steps for existing databases.
- `reference_data.sql` contains environment-independent maps, operators, and categories.
- `demo_data.sql` contains optional demo strategies and submissions with explicit sides.

Startup enables foreign keys and a 10-second busy timeout, then performs these steps in one transaction:

1. Execute `mainschema.sql`.
2. Apply pending migrations in ascending version order.
3. Seed reference data and generic bombsites.
4. Import repository-provided default media, preserving administrator choices.
5. Seed demo data only when `Seeding:IncludeDemo` is enabled.
6. Commit the transaction.

A failure rolls back database changes and fails startup. Initialization never deletes the database or user content. Runtime default files restored before a rollback may remain on disk; a later successful import reconciles their metadata.

## Applied migrations

`schema_migrations` records `version`, `name`, and `applied_at`. A migration is recorded only after its step succeeds.

| Version | Name | Purpose |
| --- | --- | --- |
| 1 | `add_bombsite_columns` | Adds strategy and submission bombsite references when missing. |
| 2 | `add_explicit_strategy_sides` | Adds nullable side columns and backfills only legacy rows whose relations unanimously identify a side. |
| 3 | `add_media_assets_and_map_layouts` | Adds media metadata, operator asset references, and versioned map layouts. |
| 4 | `add_versioned_strategy_sketches` | Adds nullable sketch JSON text columns to strategies and pending submissions. |
| 5 | `add_strategy_video_timecodes` | Adds nullable `start_sec` and `end_sec` columns to strategies and pending submissions. |

Migration 1 checks for existing columns, so a legacy database that already has `bombsite_id` but no `schema_migrations` initializes without duplicate-column errors. Other steps also use existence checks where an existing installation may already contain the structure.

Nullable legacy columns are deliberate. A legacy strategy with unknown or mixed-side relations keeps a null side instead of receiving an invented value. New API writes require an explicit side. Old sketch columns remain null until a moderator supplies a sketch.

## Adding a migration

1. Add a new migration with the next integer version and a descriptive stable name in `DatabaseMigrator.Migrations`.
2. Make the step transactional and non-destructive. Add idempotent checks when existing installations may already contain the change.
3. Update canonical `mainschema.sql` so an empty database reaches the same final schema.
4. Add queries and Dapper mappings for the new structure.
5. Extend `DatabaseMigrationTests` for fresh, upgraded, repeated, and row-preserving initialization as applicable.
6. Update this table and the relevant API documentation.

Once a migration version has been completed and committed, do not edit it. Make subsequent corrections in a new migration.

## Verification

Run from `Back/MapifyBackend`:

```bash
dotnet test MapifyBackend.sln -c Release
```

The migration tests cover empty databases, databases with and without bombsite columns, repeated initialization, side backfill behavior, existing-row preservation, and fresh-versus-upgraded final schemas. Migration 5 coverage also upgrades a pre-5 database, verifies that existing public and pending rows retain their data with null timecodes, and checks the four nullable range columns on fresh and upgraded databases.

## Backup and relocation

In Docker, `/app/data` contains both `database.db` and the `media/` directory. Back up and restore them together so metadata, sketches, and asset content remain consistent. Stop the backend while copying the SQLite file and media, or use SQLite's online backup mechanism for the database and coordinate the media copy with it.

To relocate an installation, mount the backed-up directory at `/app/data`, or update both `ConnectionStrings__Default` and `Media__Root` to the new locations. Selecting only a new database filename creates an empty database; it does not copy existing rows or media.
