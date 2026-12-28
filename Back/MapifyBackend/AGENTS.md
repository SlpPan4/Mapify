# Mapify Backend — Agent Guide

This document is a quick reference for AI coding agents working on the MapifyBackend project. Constructor-specific contracts are maintained in `docs/MIGRATIONS.md`, `docs/MEDIA.md`, and `docs/SKETCH_SCHEMA_V1.md`; update them with related changes.

## Project Overview

MapifyBackend is an ASP.NET Core Web API for the Mapify application. It stores and serves video-game Rainbox Six Siege strategies data: **maps**, **strategies** ("strats"), **categories**, and **operators**. It also supports a public submission workflow where users can propose new strats/categories; proposals land in pending tables and are promoted to public tables only after admin approval.

The solution contains the main web project (`MapifyBackend/MapifyBackend.csproj`) and an xUnit integration-test project (`MapifyBackend.IntegrationTests/MapifyBackend.IntegrationTests.csproj`).

## Technology Stack

- **Runtime / Framework:** .NET 10 (`net10.0`), ASP.NET Core Web API
- **Language:** C# 13 with `ImplicitUsings` and `Nullable` enabled
- **Database:** SQLite via `Microsoft.Data.Sqlite`
- **Data access:** Dapper (`Dapper` 2.1.72); no ORM is used or referenced
- **Rate limiting:** `Microsoft.AspNetCore.RateLimiting` (built into ASP.NET Core)
- **Image validation:** SkiaSharp; uploaded content is decoded as PNG, JPEG, or WebP
- **Serialization:** System.Text.Json with `JsonStringEnumConverter` for enum output and discriminated sketch elements
- **IDE metadata:** JetBrains Rider / IntelliJ IDEA files under `.idea/`

## Project Structure

```text
MapifyBackend/
├── Program.cs                              # Entry point, DI, trusted proxy, middleware, admin-key resolution
├── appsettings.Development.json            # Dev admin key + CORS origins (safe to commit)
├── MapifyBackend.csproj                    # Project file and NuGet references
├── Controllers/                            # ASP.NET Core API controllers
│   ├── AdminMapsController.cs
│   ├── AdminOperatorsController.cs             # Operator/gadget icon uploads
│   ├── AssetsController.cs                     # Public immutable asset content
│   ├── CategoriesController.cs
│   ├── MapsController.cs
│   ├── OperatorsController.cs
│   ├── ReferenceController.cs
│   ├── StratsController.cs
│   └── SubmissionsController.cs
├── Assets/Defaults/                        # Repository media manifest and default images
├── Media/                                  # Upload/storage services and idempotent default import
├── Sketches/                               # Typed schema 1 contract, validation, Dapper JSON handler
├── database_files/
│   ├── DatabaseInitializer.cs              # Ordered transactional initialization and seeding
│   ├── Migrations/DatabaseMigrator.cs      # Versioned, recorded SQLite migrations
│   ├── DatabaseService.cs                  # Main Dapper/SQLite data access (partial class)
│   ├── mainschema.sql                      # Table DDL only
│   ├── reference_data.sql                  # Maps, current operators/categories (always seeded)
│   ├── demo_data.sql                       # Demo strats, pending submissions, and relations
│   ├── Entities/                           # Plain domain models
│   │   ├── Bombsite.cs
│   │   ├── Category.cs
│   │   ├── CategorySubmission.cs
│   │   ├── Map.cs
│   │   ├── Operator.cs
│   │   ├── Strat.cs
│   │   └── StratSubmission.cs
│   └── Services/                           # Thin service layer
│       ├── BombsiteService.cs
│       ├── CategoryService.cs
│       ├── MapService.cs
│       ├── OperatorService.cs
│       ├── ReferenceService.cs
│       ├── StratService.cs
│       └── SubmissionService.cs
└── Utility/
    ├── InputValidator.cs                   # Request validation helpers
    ├── Api/                                # API-level plumbing
    │   ├── ApiKeyAuthMiddleware.cs         # X-Api-Key check for admin/mutating routes
    │   ├── ApiResponse.cs                  # Standard response envelope
    │   ├── SubmissionLimits.cs             # Public body-size and relation-count limits
    │   └── SubmissionRateLimitOptions.cs   # Rate-limit settings for public submission POSTs
    ├── DataNormalizingHelpers/StringHelper.cs
    ├── DTOs/                               # API request models
    │   ├── BombsiteRequest.cs
    │   ├── CategoryRequest.cs
    │   ├── CategorySubmissionRequest.cs
    │   ├── MapRequest.cs
    │   ├── StratRequest.cs
    │   └── StratSubmissionRequest.cs
    └── Enums/Side.cs                       # Attack / Defense enum

MapifyBackend.IntegrationTests/
├── ControllerTestsBase.cs                  # Per-test WebApplicationFactory setup; Client sends X-Api-Key by default
├── CustomWebApplicationFactory.cs          # Isolated temp database/media; explicit test key and settings
├── HttpResponseMessageExtensions.cs        # Test JSON helpers (includes enum converter)
├── AdminAuthTests.cs                       # API-key middleware coverage (401 / public routes)
├── AdminMapsControllerTests.cs             # Admin map/bombsite CRUD + API-key coverage
├── CategoriesControllerTests.cs
├── CategoryManagementTests.cs              # Category update, uniqueness, side safety, API key
├── DatabaseSeedingTests.cs                 # Demo/reference modes, idempotency, user-data preservation
├── DatabaseMigrationTests.cs               # Fresh/legacy/repeated migration and final-schema coverage
├── StrategySideTests.cs                    # Explicit side persistence and relation consistency
├── MediaAssetTests.cs                      # Defaults, uploads, replacement, validation, asset delivery
├── SketchWorkflowTests.cs                  # Schema validation and submission-to-public persistence
├── MapsControllerTests.cs
├── OperatorsControllerTests.cs
├── OperatorManagementTests.cs              # Operator CRUD, usage guards, API key
├── StratsControllerTests.cs
├── VideoUrlValidationTests.cs              # Valid/invalid URLs on every strat mutation, no DB writes
├── StrategyVideoTimecodeTests.cs           # Shared-link ranges, mutation validation, approval persistence
├── OptionalVideoTests.cs                   # Null-video normalization, content invariant, approval guards
├── SubmissionsControllerTests.cs
├── SubmissionsRateLimitTests.cs           # Rate-limit policy coverage (429)
├── ForwardedHeadersTests.cs               # Trusted gateway, client partitions, and forged-header rejection
└── ProductionConfigurationTests.cs        # Production key validation and clean startup
```

## Runtime Architecture

1. `Program.cs` builds the web app, registers services, accepts forwarded IP/protocol headers only from `ForwardedHeaders:KnownProxies`, applies the `AppCors` policy (origins from `Cors:AllowedOrigins`), enables rate limiting (`UseRateLimiter`), registers `ApiKeyAuthMiddleware`, and maps controllers. Production Compose configures only the fixed Caddy gateway address as trusted.
2. After the host is built and configuration overrides are visible, `DatabaseInitializer.EnsureDatabaseCreated()` applies canonical DDL, ordered migrations, `reference_data.sql`, generic bombsites, repository default media, and optional `demo_data.sql`. All database steps run in one transaction with `busy_timeout`; on failure the app fails fast without deleting the database.
3. `DatabaseService` is registered as a singleton and opens a new `SqliteConnection` per operation, enabling `PRAGMA FOREIGN_KEYS = ON` each time.
4. Service classes are registered as scoped and contain the application logic between controllers and `DatabaseService`.
5. Controllers accept JSON requests, call validators/services, and return JSON responses.

### Dependency Injection Lifetimes

- `DatabaseService` — Singleton
- `StratService`, `CategoryService`, `MapService`, `OperatorService`, `BombsiteService`, `SubmissionService`, `ReferenceService`, `MediaService`, `SketchService` — Scoped
- `MediaOptions`, `MediaStorage` — Singleton

### Constructor media and sketches

- Strategy and pending-submission side is explicit on every new write. Relations must match it; unresolved legacy rows may retain null side.
- `SketchDocument` is a typed schema 1 object with operator/note discriminators. `SketchDocumentTypeHandler` serializes it to `sketch_json` TEXT only at the Dapper boundary. Keep future element types discriminated and versioned.
- Sketch coordinates are finite layout pixels. Layout/canvas and non-null operator-icon references are validated against the strategy map and media metadata. A null sketch `assetId` represents an initials-only placeholder. Sketch operators never join filter relations.
- Layouts and assets are immutable. New uploads create new asset IDs; activating a layout does not rewrite sketches. Old assets remain available.
- Runtime files belong below `Media:Root`, with metadata in SQLite. Docker stores database and media together on `/app/data`.
- Repository defaults are imported idempotently by stable asset key. They never reactivate over an admin layout or replace custom operator icons.
- Backend rendering/export and future element tools are intentionally not implemented.

## Build, Run, and Test

### Requirements

- .NET 10 SDK (verified: `10.0.302`)

If the SDK is not installed, options include:

- **Installer:** download the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0 and run it.
- **winget:** `winget install Microsoft.DotNet.SDK.10`
- **Install script (PowerShell):**
  ```powershell
  Invoke-WebRequest -Uri https://dot.net/v1/dotnet-install.ps1 -OutFile dotnet-install.ps1
  .\dotnet-install.ps1 -Channel 10.0
  ```

After installation, verify with `dotnet --version`.

### Build the solution

```bash
dotnet build MapifyBackend.sln
```

### Run the API locally

```bash
dotnet run --project MapifyBackend/MapifyBackend.csproj
```

By default ASP.NET Core will listen on `http://localhost:{port}` (the exact port is chosen by Kestrel if no `launchSettings.json` is present; the repository does not contain one).

### Test projects

The solution includes `MapifyBackend.IntegrationTests`, an xUnit project that uses `WebApplicationFactory<Program>` with an isolated temp-file SQLite database and media directory for each test.

Run the tests:

```bash
dotnet test MapifyBackend.sln
```

New controller tests should follow the existing pattern in `MapifyBackend.IntegrationTests/*ControllerTests.cs`: inherit `ControllerTestsBase`, use `Client` to call the API, and deserialize responses with `ReadApiResponseAsync<T>()` (it configures `JsonStringEnumConverter` for the `Side` enum).

## API Routing Summary

All controllers live under `/api`:

- `/api/strats` — read/create/delete strats, get strats by category/map/operator, assign/remove categories, enriched summaries
- `/api/maps` — read all maps, read one map with its bombsites
- `/api/reference` — public maps/bombsites/active layouts, categories, and operators/icon URLs
- `/api/assets/{id}/content` — public immutable asset content
- `/api/categories` — read/create/update/delete categories
- `/api/operators` — read/create/update/delete operators, assign/remove operators from strats
- `/api/submissions` — public user submissions
  - `POST /api/submissions/strats`
  - `POST /api/submissions/categories`
- `/api/submissions/admin/...` — pending submission review (list, approve, reject)
- `/api/admin/maps` — admin map/bombsite CRUD and `POST /api/admin/maps/{id}/layout`
- `/api/admin/operators/{id}/icon` and `/gadget-icon` — multipart icon uploads
- `PUT /api/strats/{id}/sketch` — replace/clear a published sketch
- `PUT /api/submissions/admin/strats/{id}/sketch` — replace/clear a pending sketch

See `API_DOCUMENTATION.md` for full request/response details.

## Code Style and Conventions

- Use the existing namespace style: `MapifyBackend.<folder>`.
- Entity/DTO property names use PascalCase. Some JSON output uses camelCase aliases mapped via Dapper (`videoUrl`, `mapId`, etc.). Entity properties have public setters so they can be both mapped by Dapper and round-tripped through `System.Text.Json` in integration tests.
- The `Side` enum is serialized as a JSON string (`Attack`, `Defense`).
- Map names are normalized with `StringHelper.Capitalize` in request DTOs (`StratRequest`). Public submissions use `MapId` instead.
- All database I/O in `DatabaseService` and the service layer is asynchronous (`async`/`await`). Match the existing pattern when adding new data-access methods.
- Controllers return `IActionResult` and wrap errors in anonymous objects like `new { error = "..." }` or `new { message = "..." }`.

## Important Implementation Notes

- **API-key authentication** is implemented in `Utility/Api/ApiKeyAuthMiddleware.cs`: everything under `/api/admin` and `/api/submissions/admin`, plus all mutating requests to `/api/strats`, `/api/categories`, `/api/operators`, requires the `X-Api-Key` header. The key comes from `AdminApi:Key` (env var `AdminApi__Key`); in Development it falls back to the public dev key `mapify-dev-admin-key` from `appsettings.Development.json`. Outside Development the app fails fast if the key is missing, equals the dev key, or is shorter than 32 characters. The key is resolved after `builder.Build()` so `ConfigureAppConfiguration` overrides in tests apply.
- **Rate limiting** protects the public submission POSTs (`POST /api/submissions/strats`, `POST /api/submissions/categories`) via the named policy `submissions` (`Microsoft.AspNetCore.RateLimiting`, fixed window per client IP). Limits come from `RateLimiting:Submissions` (`PermitLimit`, `WindowSeconds`; defaults 10 per 60 s) and are resolved from DI per request so tests can override them. Over-limit requests get `429`.
- **Submission cost limits** use `SubmissionLimits`: both public POST actions have a 512 KiB `RequestSizeLimit`, and strategy category/operator arrays each have a 64-entry cap in `InputValidator`. Kestrel returns `413` for oversized bodies. The in-memory test host does not enforce this server feature, so `production-test.sh` verifies the actual `413` behavior through Caddy and Kestrel.
- **CORS** uses the named policy `AppCors`: origins come from `Cors:AllowedOrigins`; an empty list means allow-all in Development and deny-by-default in Production.
- **Database is file-based SQLite**, configured by `ConnectionStrings:Default` (Docker default `/app/data/database.db`). Canonical DDL and ordered migrations run transactionally, successful versions are recorded in `schema_migrations`, and repeated initialization preserves rows and avoids duplicates.
- **Schema and content seeds are separate:** `mainschema.sql` contains only DDL; `reference_data.sql` contains environment-independent reference content; `demo_data.sql` contains demo strats/submissions and their relations. Generic bombsites are seeded by `DatabaseInitializer.SeedBombsites`.
- **Demo seeding is explicit and safe by default:** `Seeding:IncludeDemo` (environment variable `Seeding__IncludeDemo`) controls `demo_data.sql`. Development defaults to `true` and sets it explicitly in `appsettings.Development.json`; integration tests set it explicitly in `CustomWebApplicationFactory`; outside Development an omitted setting defaults to `false`. Production data is created at runtime through the admin/public APIs, not loaded from a SQL fixture.
- Disabling demo seeding never deletes existing rows. Old demo records in an existing database are retained, and IDs are never used as a reason to delete or replace user data. For a clean production database, start with a new empty volume.

## Security Considerations

- `SQLitePCLRaw.lib.e_sqlite3` is pinned to 2.1.13 in the csproj because the transitive 2.1.11 carries the high-severity advisory `GHSA-2m69-gcr7-jv3q`. When `Microsoft.Data.Sqlite` is updated to a version that pulls a fixed native library, the pin can be removed.
- Admin and mutating routes are protected by the `X-Api-Key` middleware; keep it ahead of `MapControllers` and never expose the production key in the repository.
- User input is validated in `InputValidator`, but SQL is written manually with Dapper parameters. Continue using parameterized queries; never concatenate user input into SQL strings.
- CORS allows only the origins listed in `Cors:AllowedOrigins`; add deployment origins there (or via `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, ... env vars) instead of reverting to allow-all.
- The SQLite database and runtime media require persistent writable storage with appropriate permissions. Docker uses `/app/data`; back up and relocate both together. Runtime media and database files must not be committed.
- Production trusts forwarding headers only from the fixed Caddy IP configured in `docker-compose.production.yaml`; the backend host port must remain loopback-only. Caddy preserves Cloudflare's `X-Forwarded-Proto` and falls back to the incoming scheme for local HTTP checks. A Tunnel-based restore uses `restore.sh ... --tunnel`; omit that flag for local/non-Tunnel installations. See `docs/PRODUCTION.md` for deployment, proxy, backup, and restore operations.

## Common Tasks

### Add a new API endpoint

1. Add or extend a controller in `MapifyBackend/Controllers/`.
2. Implement business logic in the matching service under `MapifyBackend/database_files/Services/`.
3. Add raw SQL methods to `MapifyBackend/database_files/DatabaseService.cs`.
4. If the request shape changes, add/update a DTO in `MapifyBackend/Utility/DTOs/` and validation in `InputValidator.cs`.
5. Update `API_DOCUMENTATION.md` if the endpoint is user-facing.

### Change the database schema

1. Edit `MapifyBackend/database_files/mainschema.sql` for DDL only. Keep reference changes in `reference_data.sql` and optional demo fixtures in `demo_data.sql`.
2. Add the next transactional, non-destructive migration to `Migrations/DatabaseMigrator.cs`; make steps idempotent where existing installations may already contain the structure. Never edit a completed migration version—use a new version. Do not introduce EF Core or a heavy migration framework.
3. If tables are new, Dapper queries in `DatabaseService.cs` will need matching SELECT/INSERT/UPDATE methods.
4. Rebuild and run migration tests plus the full suite; `DatabaseInitializer` applies canonical DDL, migrations, seeds, and default media on startup without deleting user content.
5. Update `docs/MIGRATIONS.md` and affected API/schema guides.

### Add tests

Add test classes to the existing `MapifyBackend.IntegrationTests` project:

1. Inherit `ControllerTestsBase` to get a fresh `WebApplicationFactory`/`HttpClient` per test.
2. Call endpoints through `Client` and assert status codes / response envelopes.
3. For typed responses that include the `Side` enum, use `response.ReadApiResponseAsync<T>()` from `HttpResponseMessageExtensions` so the enum string values deserialize correctly.
4. Avoid sharing mutable state between tests; the base class creates a new isolated database for each test.

Only create a new test project if you need unit tests that do not require the full ASP.NET Core host.
