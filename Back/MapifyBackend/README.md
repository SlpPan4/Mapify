# MapifyBackend

ASP.NET Core Web API for the Mapify project. Stores and serves Rainbow Six Siege strategy data: maps, bombsites, strats, categories, operators, and a public submission workflow with admin approval.

## Tech Stack

- **Runtime:** .NET 10 (`net10.0`)
- **Framework:** ASP.NET Core Web API
- **Database:** SQLite via `Microsoft.Data.Sqlite`
- **Data Access:** Dapper 2.1.72
- **Serialization:** System.Text.Json with `JsonStringEnumConverter`
- **Tests:** xUnit integration tests using `WebApplicationFactory<Program>`

## Project Structure

```text
MapifyBackend/
├── Program.cs                              # Entry point, DI, middleware, CORS, rate limiting
├── MapifyBackend.csproj                    # Project file and NuGet references
├── Controllers/                            # API controllers
│   ├── AdminMapsController.cs              # Admin map + bombsite CRUD (requires the API key)
│   ├── CategoriesController.cs
│   ├── MapsController.cs
│   ├── OperatorsController.cs
│   ├── ReferenceController.cs          # Combined public filter reference data
│   ├── StratsController.cs
│   └── SubmissionsController.cs
├── database_files/
│   ├── DatabaseInitializer.cs              # Runs schema script on startup, seeds maps/bombsites (single transaction)
│   ├── DatabaseService.cs                  # All Dapper/SQLite data access
│   ├── mainschema.sql                      # Table DDL only
│   ├── reference_data.sql                  # Maps, current operators/categories (always seeded)
│   ├── demo_data.sql                       # Optional demo strats/submissions and relations
│   ├── Entities/                           # Plain domain models
│   └── Services/                           # Thin service layer
└── Utility/
    ├── Api/                                # API-level plumbing
    │   ├── ApiKeyAuthMiddleware.cs         # X-Api-Key check for admin/mutating routes
    │   ├── ApiResponse.cs                  # Generic API response envelope
    │   └── SubmissionRateLimitOptions.cs   # Rate-limit settings for public submission POSTs
    ├── InputValidator.cs                   # Request validation
    ├── DataNormalizingHelpers/StringHelper.cs
    ├── DTOs/                               # API request/response models
    └── Enums/Side.cs                       # Attack / Defense enum

MapifyBackend.IntegrationTests/
├── ControllerTestsBase.cs
├── CustomWebApplicationFactory.cs
├── HttpResponseMessageExtensions.cs
├── AdminAuthTests.cs                       # API-key middleware coverage (401 / public routes)
├── AdminMapsControllerTests.cs             # Admin map/bombsite CRUD
├── SubmissionsRateLimitTests.cs            # Rate-limit policy coverage (429)
└── *ControllerTests.cs
```

## Build & Run

Requires .NET 10 SDK.

```bash
# Build the solution
dotnet build MapifyBackend.sln

# Run the API
dotnet run --project MapifyBackend/MapifyBackend.csproj
```

By default Kestrel listens on `http://localhost:{port}` (no `launchSettings.json` is included, so the port is chosen automatically).

## Run Tests

```bash
dotnet test MapifyBackend.sln
```

Integration tests use a temporary SQLite database per test via a custom `WebApplicationFactory`. The factory explicitly sets `Seeding:IncludeDemo=true` by default so demo fixtures never depend on the launch environment; reference-only tests explicitly set `false`.

## Database initialization and content seeding

Startup initialization is transactional and idempotent. It never resets the SQLite file or deletes existing user content.

- `MapifyBackend/database_files/mainschema.sql` contains table DDL only.
- `MapifyBackend/database_files/reference_data.sql` seeds maps, current operators, and current categories in every environment. `DatabaseInitializer.SeedBombsites` adds the generic `Site A`–`Site D` and `All` bombsites.
- `MapifyBackend/database_files/demo_data.sql` contains 10 demo strats, 6 demo pending strat submissions, and their category/operator relations. There are no demo pending category submissions.
- Real production strats and submissions are runtime data created through admin/public APIs. There is no production SQL content fixture.

`Seeding:IncludeDemo` controls demo data. Set it with the `Seeding__IncludeDemo=true` environment variable when needed.

ASP.NET Core reads these values from either JSON configuration or environment variables. The JSON paths are `AdminApi:Key`, `Seeding:IncludeDemo`, and `ConnectionStrings:Default`; their environment-variable equivalents are `AdminApi__Key`, `Seeding__IncludeDemo`, and `ConnectionStrings__Default` (a double underscore replaces `:`). Outside Development, provide admin keys through the environment or a secret manager rather than committing them to an appsettings file.

For example, an appsettings file can select the SQLite database independently of the backend source files:

```json
{
  "ConnectionStrings": {
    "Default": "Data Source=/var/lib/mapify/database.db"
  },
  "Seeding": {
    "IncludeDemo": false
  }
}
```

Use an absolute path that the backend process can write. SQLite creates the database file, but the parent directory must already exist. A Windows path can be written as `Data Source=C:/MapifyData/database.db`. Selecting a new filename creates a separate empty database; it does not copy or delete the previous file.

| Environment | Default behavior |
| --- | --- |
| Development | Demo enabled (`true` by convention and explicitly in `appsettings.Development.json`) |
| Integration tests | Explicitly enabled by `CustomWebApplicationFactory`; reference-only tests explicitly pass `false` |
| Other environments, including Production | Disabled (`false`) unless explicitly configured |

Disabling demo seeding does not remove records that already exist. Existing demo IDs are not treated as proof that a row is disposable, so user data at those IDs is preserved. For a clean production start, use a new empty SQLite volume; never reuse a development volume expecting startup to clean it.

## API Overview

All endpoints live under `/api`. Full request/response details are in [`API_DOCUMENTATION.md`](API_DOCUMENTATION.md).

### Public read endpoints

- `GET /api/strats` — list strats, optional filters: `name`, `mapId`, `categoryId`, `operatorId`
- `GET /api/strats/{id}` — full strat details (map, bombsite, categories, operators)
- `GET /api/strats/category/{id}`
- `GET /api/strats/bymap/{id}`
- `GET /api/strats/byoperator/{id}`
- `GET /api/strats/maps/{id}`
- `GET /api/strats/maps/byname/{mapName}`
- `GET /api/maps` — list maps
- `GET /api/maps/{id}` — map with its bombsites
- `GET /api/reference` — combined reference payload: all maps with bombsites, categories, and operators
- `GET /api/categories`
- `GET /api/categories/{id}`
- `GET /api/operators`
- `GET /api/operators/{id}`
- `GET /api/operators/by-name/{name}`

### Trusted/admin mutations

- `POST /api/strats` → `201 Created`
- `PUT /api/strats/{id}`
- `PATCH /api/strats/{id}`
- `DELETE /api/strats/{id}`
- `POST /api/strats/assign/strat/{stratId}/category/{categoryId}`
- `POST /api/categories` → `201 Created`
- `PUT /api/categories/{id}`
- `DELETE /api/categories/{id}`
- `POST /api/operators` → `201 Created`
- `PUT /api/operators/{id}`
- `DELETE /api/operators/{id}`
- `POST /api/operators/{operatorId}/assign/{stratId}`
- `DELETE /api/operators/{operatorId}/remove/{stratId}`

### Admin maps & bombsites

- `POST /api/admin/maps` → `201 Created`
- `PUT /api/admin/maps/{id}`
- `DELETE /api/admin/maps/{id}`
- `POST /api/admin/maps/{mapId}/bombsites` → `201 Created`
- `PUT /api/admin/maps/{mapId}/bombsites/{id}`
- `DELETE /api/admin/maps/{mapId}/bombsites/{id}`

### Public submissions

- `POST /api/submissions/strats` → `201 Created`
- `POST /api/submissions/categories` → `201 Created`

### Admin review (pending submissions)

- `GET /api/submissions/admin/strats`
- `GET /api/submissions/admin/strats/{id}`
- `POST /api/submissions/admin/strats/{id}/approve`
- `DELETE /api/submissions/admin/strats/{id}`
- `GET /api/submissions/admin/categories`
- `GET /api/submissions/admin/categories/{id}`
- `POST /api/submissions/admin/categories/{id}/approve`
- `DELETE /api/submissions/admin/categories/{id}`

## Response Format

All responses use a single envelope:

```json
{
  "status": 200,
  "data": { ... },
  "message": null,
  "error": null
}
```

- `status` — HTTP status code.
- `data` — payload on success.
- `message` — human-readable summary.
- `error` — error description.

## Important Notes

- **Authentication:** admin submission endpoints, the admin map/bombsite routes under `/api/admin/maps`, and all mutating requests to `/api/strats`, `/api/categories`, `/api/operators` require the `X-Api-Key` header (see `Utility/Api/ApiKeyAuthMiddleware.cs`). The key comes from `AdminApi:Key` (env var `AdminApi__Key`); outside Development the app refuses to start with a missing or default key.
- **Strategy submissions validate side consistency:** when submitting a strategy, all selected `categoryIds` must share the same `side`, all selected `operatorIds` must share the same `side`, and the two sides must match if both lists are provided.
- **Bombsites:** every map is seeded with `Site A`–`Site D` and `All`; a strat can be tagged with a bombsite, which must belong to its map.
- **Public submission endpoints are rate limited** per client IP (fixed window, default 10 requests per 60 seconds; configured via `RateLimiting:Submissions`). Over-limit requests get `429 Too Many Requests`.
- **CORS** uses the named policy `AppCors`: origins come from `Cors:AllowedOrigins` (dev default `http://localhost:5173`); an empty list means allow-all in Development and deny-by-default in Production.
- **Reference safety:** operator/category names are trimmed and case-insensitively unique. Used operators and categories can be renamed, but changing their side returns `409 Conflict`; deleting a used operator or category also returns `409`. New operator/category mutations require the same `X-Api-Key` middleware as other admin mutations.
- **Video URLs:** strategy create/update/patch and public strategy submissions require an absolute HTTP(S) URL with a host. Invalid URLs return `400` before any database write; supported platforms are not restricted to YouTube.
- **Database** is file-based SQLite (`database.db`) initialized on every startup in a single transaction. Schema, reference data, and optional demo data are separate scripts. Existing data is preserved thanks to `CREATE TABLE IF NOT EXISTS` and `INSERT OR IGNORE`; on initialization failure the app fails fast and the database file is left untouched.
