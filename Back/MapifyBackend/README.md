# MapifyBackend

ASP.NET Core Web API for Mapify. It stores Rainbow Six Siege maps, bombsites, strategies, categories, operators, versioned constructor sketches, media metadata, and public submissions with admin approval.

## Technology

- .NET 10 / ASP.NET Core Web API
- SQLite through `Microsoft.Data.Sqlite`
- Dapper 2.1.72 for data access; no ORM
- System.Text.Json, including discriminated sketch elements
- SkiaSharp for raster-image validation and dimensions
- xUnit integration tests with `WebApplicationFactory<Program>`

## Project layout

```text
MapifyBackend/
├── Program.cs                         # Configuration, DI, middleware, startup initialization
├── Controllers/                       # Public, admin, submission, upload, and asset APIs
├── Assets/Defaults/                   # Repository media manifest and immutable default images
├── Media/                             # Upload validation, storage, and default import
├── Sketches/                          # Typed schema 1 documents, validation, Dapper JSON handler
├── database_files/
│   ├── DatabaseInitializer.cs         # Transactional initialization and seeding
│   ├── Migrations/DatabaseMigrator.cs # Ordered, recorded SQLite migrations
│   ├── DatabaseService*.cs            # Dapper data access
│   ├── mainschema.sql                 # Canonical DDL for a fresh database
│   ├── reference_data.sql             # Maps, operators, and categories
│   ├── demo_data.sql                  # Optional demo strategies and submissions
│   ├── Entities/
│   └── Services/
└── Utility/                           # DTOs, validation, envelopes, API-key middleware

docs/
├── MIGRATIONS.md
├── MEDIA.md
└── SKETCH_SCHEMA_V1.md

MapifyBackend.IntegrationTests/        # Isolated HTTP and database integration tests
```

## Build, run, and test

Requires the .NET 10 SDK.

```bash
dotnet build MapifyBackend.sln -c Release
dotnet test MapifyBackend.sln -c Release
dotnet run --project MapifyBackend/MapifyBackend.csproj
```

Kestrel listens on `http://localhost:{port}` when no URL is configured. Every integration test receives a temporary SQLite database and media directory. Demo data is enabled by default in the test factory; reference-only tests disable it.

## Configuration

ASP.NET Core environment variables use a double underscore in place of `:`. Important settings:

| JSON setting | Environment variable | Purpose |
| --- | --- | --- |
| `AdminApi:Key` | `AdminApi__Key` | Required unique admin key outside Development |
| `ConnectionStrings:Default` | `ConnectionStrings__Default` | SQLite connection string |
| `Seeding:IncludeDemo` | `Seeding__IncludeDemo` | Optional demo content; false by default outside Development |
| `Media:Root` | `Media__Root` | Writable runtime asset directory |
| `Media:MaxFileBytes` | `Media__MaxFileBytes` | Upload byte limit; default 10 MiB |
| `Media:MaxWidth` / `Media:MaxHeight` | `Media__MaxWidth` / `Media__MaxHeight` | Raster dimension limits; default 8192 each |
| `Media:LayoutCanvasWidth` / `Media:LayoutCanvasHeight` | `Media__LayoutCanvasWidth` / `Media__LayoutCanvasHeight` | Required layout dimensions; default 1280×840 |
| `Cors:AllowedOrigins` | `Cors__AllowedOrigins__0`, ... | Allowed browser origins |
| `RateLimiting:Submissions` | `RateLimiting__Submissions__...` | Public submission fixed-window limits |

Example:

```json
{
  "ConnectionStrings": {
    "Default": "Data Source=/var/lib/mapify/database.db"
  },
  "Seeding": {
    "IncludeDemo": false
  },
  "Media": {
    "Root": "/var/lib/mapify/media",
    "MaxFileBytes": 10485760,
    "MaxWidth": 8192,
    "MaxHeight": 8192,
    "LayoutCanvasWidth": 1280,
    "LayoutCanvasHeight": 840
  }
}
```

Use writable absolute paths in production. The SQLite parent directory must exist. Docker Compose places both the database and media on `/app/data`, so one volume contains all runtime data.

## Initialization and content

Startup enables foreign keys and a busy timeout, then executes canonical DDL, ordered migrations, reference/bombsite seeds, default media import, and optional demo seed in one transaction. Each successful migration is recorded in `schema_migrations`. Repeated initialization is idempotent and preserves user data.

- `mainschema.sql` is the fresh-database schema, not a replacement for migrations.
- `reference_data.sql` always seeds current maps, operators, and categories.
- Generic `Site A`–`Site D` and `All` bombsites are seeded per map.
- `demo_data.sql` contains 10 strategies and 6 pending strategy submissions with explicit sides.
- Production strategies and submissions are runtime API data, not a production content fixture.
- Repository defaults currently contain only Bank layout v1 (1280×840). Startup imports missing defaults without replacing admin layouts or icons.

Disabling demo seeding never deletes existing rows. See [the migration guide](docs/MIGRATIONS.md) for upgrade behavior and [the media guide](docs/MEDIA.md) for default import rules and backup instructions.

## Strategy side contract

Every new strategy and strategy submission requires `side: "Attack"` or `"Defense"`; the server never silently chooses Attack. Stored side is returned in strategy details and summaries. Legacy rows whose relations did not unanimously identify a side may return null.

Selected `categoryIds` and `operatorIds` must match that side. This applies to public submissions, admin create/update/patch, and standalone relation-assignment endpoints. Admin create and full/partial update can save side and replacement relation lists together transactionally. When changing side, supply compatible replacement lists or clear them; if omitted lists would retain cross-side relations, the entire update is rejected.

Sketch operators are visual elements and are exempt from filter side consistency. They are not added to strategy `operatorIds`. Their `assetId` may be null for an initials-only placeholder; a non-null asset must be an operator icon.

## Video references and timecodes

A strategy can omit its video when it has a non-empty sketch or description. Missing URLs are stored as empty strings to preserve the existing `NOT NULL` schema and are returned by the API as `videoUrl: null`. Non-empty links retain strict absolute HTTP(S) validation.

Optional `startSec` and `endSec` values let independent strategies reference fragments of the same external URL. Only the link and numeric boundaries are stored; the backend never downloads, proxies, transcodes, or stores video. Start defaults to `0` when omitted, and end defaults to the natural end. A start can be zero or positive, end must be greater than the effective start, and timecodes require a video. Submission approval validates and copies both values.

Player behavior is platform-dependent: TikTok uses official player messages for fragment seeking and looping, with boundary precision limited by `onCurrentTime` event cadence. YouTube uses native `start`/`end` embed parameters. Instagram requires manual seeking. Direct MP4 links use the browser video element. See [API_DOCUMENTATION.md](API_DOCUMENTATION.md) for mutation and PATCH-null semantics.

## Sketch and submission flow

1. `POST /api/submissions/strats` accepts side, map, filter relations, and an optional typed `sketch` object.
2. The service validates relations and schema 1 sketch references, coordinates, canvas, and limits before inserting the pending row.
3. `GET /api/submissions/admin/strats/{id}` returns the pending typed sketch.
4. `POST /api/submissions/admin/strats/{id}/approve` copies all strategy data and the complete sketch to public tables in one transaction.
5. `GET /api/strats/{id}` returns the public typed sketch.

Old rows return `"sketch": null`. Moderators can replace or clear sketches with:

- `PUT /api/submissions/admin/strats/{id}/sketch`
- `PUT /api/strats/{id}/sketch`

The body is `{ "sketch": { ... } }` or `{ "sketch": null }`. Schema 1 supports operator and note elements only. See [the sketch schema guide](docs/SKETCH_SCHEMA_V1.md) for the complete document, pixel semantics, and limits.

## API overview

All routes are below `/api`; full contracts and examples are in [API_DOCUMENTATION.md](API_DOCUMENTATION.md).

Public reads:

- `GET /strats`, `/strats/{id}`, `/strats/summary`, and the documented category/map/operator filters
- `GET /maps`, `/maps/{id}`
- `GET /reference` — maps with bombsites and active layout metadata, categories, and operators with icon URLs
- `GET /categories`, `/operators` and their item/lookup routes
- `GET /assets/{id}/content` — public immutable image content with caching headers

Public submissions:

- `POST /submissions/strats`
- `POST /submissions/categories`

Trusted strategy/category/operator mutations:

- `POST`, `PUT`, `PATCH`, `DELETE /strats...`
- `PUT /strats/{id}/sketch`
- `POST`, `PUT`, `DELETE /categories...` and `/operators...`
- Strategy category and operator assignment routes

Admin map, media, and review operations:

- Map and bombsite CRUD under `/admin/maps`
- `POST /admin/maps/{id}/layout`
- `POST /admin/operators/{id}/icon`
- `POST /admin/operators/{id}/gadget-icon`
- Pending list/get/approve/reject routes under `/submissions/admin`
- `PUT /submissions/admin/strats/{id}/sketch`

Everything under `/api/admin` and `/api/submissions/admin`, plus mutations to `/api/strats`, `/api/categories`, and `/api/operators`, requires `X-Api-Key`. Public reads, public submissions, and CORS preflight do not. Public submission POSTs share a fixed-window per-IP rate limit (default 10 per 60 seconds).

Responses normally use:

```json
{
  "status": 200,
  "data": { },
  "message": null,
  "error": null
}
```

## Media behavior

Runtime uploads stay below `Media:Root`, never in frontend public directories or database blobs. PNG, JPEG, and WebP are decoded and validated. SVG is rejected. Layout uploads create a new active version; old layouts and icons remain available for existing sketches. Asset URLs are returned by the API, and physical paths are never exposed.

Repository defaults are packaged into build output and Docker. See [MEDIA.md](docs/MEDIA.md) for the manifest format, instructions for adding a default, upload limits, and `/app/data` backup/relocation.

## Deliberately excluded

The backend does not render or compose sketch images, export completed sketches to PNG/SVG, or render Discord/Telegram output. Arrows, vision cones, gadget sketch elements, and other future constructor tools are not implemented. Accounts, payments, private strategies, comments, social features, and real production strategy content are also outside this foundation.
