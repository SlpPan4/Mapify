# Mapify setup guide

Mapify uses an ASP.NET Core (.NET 10) backend and Vue 3 frontends: an admin panel and a public installable PWA strategy library. Runtime data lives in SQLite and the backend media directory.

## Quick start with Docker

Install Docker Desktop, copy `.env.example` to `.env` in the repository root, and set an admin key:

```text
ADMIN_API_KEY=my-secret-key
```

The backend and admin panel must use the same key. Without `.env`, Compose uses the development key `mapify-dev-admin-key`; use a unique key outside local development.

From the repository root:

```bash
docker compose up --build
```

Services:

- **backend** — API at http://localhost:5000
- **admin-panel** — admin panel at http://localhost:5173
- **pwa** — public installable strategy library at http://localhost:4173
- **telegram-bot** — starts when `Front/Telegram/.env` contains a valid token

Both frontend services use `Front` as their Docker build context so they can include the shared schema 1 sketch renderer and coordinate utilities. The admin panel source is mounted for hot reload. The PWA service builds the production bundle and proxies `/api` to the backend. The backend database and media live together on the `backend-data` volume at `/app/data` and survive rebuilds.

Stop with `Ctrl+C` or `docker compose down`. Adding `-v` permanently deletes both the database and uploaded media volume.

### Telegram bot

Copy `Front/Telegram/.env.example` to `Front/Telegram/.env` and set the token from @BotFather:

```text
TELEGRAM_BOT_TOKEN=your-bot-token-here
```

Inside Compose the bot uses `http://backend:5000/api/`. Without its `.env`, the bot container exits while other services continue. Local non-Docker bot runs read the same file through `src/config.py`.

### Backend tests in Docker

```bash
docker compose --profile test run --rm backend-tests
```

The backend image build also runs tests and fails when they fail.

## Production beta

Production uses a separate Compose file with a Caddy gateway serving the compiled PWA and proxying the API. The backend and gateway host ports bind to loopback, SQLite and media share a configurable persistent directory, and Cloudflare Tunnel is optional. The admin panel runs locally over an SSH tunnel; the unfinished Telegram and Discord bots and all bot tokens are excluded from production.

Local production smoke test:

```bash
cp production.env.example .env.production.local
# Set a strong key, http://127.0.0.1:8080 as the public origin, and local data paths.
docker compose --env-file .env.production.local -f docker-compose.production.yaml up --build -d --wait
```

Production with Cloudflare Tunnel:

```bash
docker compose --env-file .env.production -f docker-compose.production.yaml --profile tunnel up --build -d --wait
```

See [the production operations guide](docs/PRODUCTION.md) for VPS and Cloudflare setup, environment values, local smoke testing, SSH administration, backups, restores, updates, rollback, dependency security, and the acceptance checklist. Run `deployment/scripts/production-test.sh` for the automated cold-start, persistence, submission/moderation, request-limit, and proxy tests. A Tunnel-based restore uses `restore.sh --archive BACKUP.tar.gz --yes --tunnel`; omit `--tunnel` for non-Tunnel installations.

## Environment variables and admin authentication

Admin routes and protected mutations require the `X-Api-Key` header. Compose passes `ADMIN_API_KEY` to the backend as `AdminApi__Key` and to the panel as `VITE_API_KEY`. Restart affected services after changing it.

Nested ASP.NET Core settings use a double underscore, such as `AdminApi__Key`. Compose interpolates variables from the root `.env`; Vite reads `VITE_*` values when its server starts or its bundle is built. Outside Development, the backend refuses to start with a missing or development admin key.

Manual check:

```bash
# Missing key: 401
curl -X DELETE http://localhost:5000/api/strats/1

# Configured development key: success
curl -H "X-Api-Key: mapify-dev-admin-key" http://localhost:5000/api/submissions/admin/strats
```

## Local development without Docker

Backend:

```bash
cd Back/MapifyBackend
dotnet run --project MapifyBackend/MapifyBackend.csproj --urls "http://localhost:5000"
```

Admin panel:

```bash
cd Front/Admin-panel/admin-panel
npm install
npm run dev
```

The panel opens at http://localhost:5173 and calls http://localhost:5000. Its key comes from `Front/Admin-panel/admin-panel/.env` (`VITE_API_KEY`, copied from that app's example). The backend development key is in `Back/MapifyBackend/MapifyBackend/appsettings.Development.json`.

Run backend checks from `Back/MapifyBackend`:

```bash
dotnet build MapifyBackend.sln -c Release
dotnet test MapifyBackend.sln -c Release
```

## Content seeding and migrations

Backend initialization separates:

- `mainschema.sql` — canonical DDL for a fresh database;
- `Migrations/DatabaseMigrator.cs` — ordered, recorded upgrades for existing databases;
- `reference_data.sql` — maps, current operators, and categories loaded in every environment;
- `demo_data.sql` — optional demo strategies, submissions, and relations with explicit sides.

Generic bombsites are seeded by the initializer. `Seeding:IncludeDemo` or `Seeding__IncludeDemo=true` enables demo data. Development and integration tests enable it explicitly; other environments default to false. Production strategies and submissions are runtime API data, not a production SQL fixture.

Initialization is transactional, idempotent, and non-destructive. Applied versions are recorded in `schema_migrations`. Disabling demo seeding never deletes existing demo or user records. `docker compose down -v` must not be used merely to change seed settings because it deletes runtime data.

See `Back/MapifyBackend/docs/MIGRATIONS.md` for initialization order and upgrade behavior.

## Database and media configuration

The SQLite location is configurable with `ConnectionStrings:Default` or `ConnectionStrings__Default`. Compose defaults to:

```text
ConnectionStrings__Default=Data Source=/app/data/database.db
Media__Root=/app/data/media
```

Selecting a new database filename starts a separate empty database; it does not copy or delete the previous file. Repository-provided default assets are imported automatically, and admin layout/icon uploads are stored below the media root.

PNG, JPEG, and WebP uploads are supported. Configure limits with:

- `Media__MaxFileBytes`
- `Media__MaxWidth` and `Media__MaxHeight`
- `Media__LayoutCanvasWidth` and `Media__LayoutCanvasHeight`

The root `.env.example` lists defaults. Existing layouts and sketches retain their original dimensions and assets when settings or active layouts change. Admins upload replacement map layouts from **Maps** and operator/gadget icons from **Operators**; uploads use multipart requests with the configured admin key and refresh reference metadata after success.

### Backup and relocation

Back up `/app/data` as one unit so SQLite metadata and referenced media remain together. Production uses `deployment/scripts/backup.sh` for a consistent offline copy and `restore.sh` for a confirmed restore into an empty directory; see [the production operations guide](docs/PRODUCTION.md).

To relocate an installation, mount the backed-up directory at `/app/data`, or update `ConnectionStrings__Default` and `Media__Root` together. Restoring only the database does not restore asset content.

## External video fragments

Strategies can share the same external video link while keeping independent maps, bombsites, sides, relations, and `startSec`/`endSec` ranges. The admin create form accepts seconds or `mm:ss`, previews the selected fragment, and offers **Save & add another from this link** while a URL is present. Video is optional when a strategy has a sketch or description.

Timed TikTok videos use the official Embed Player and return to the configured start near the end boundary; exact loop timing depends on the player's `onCurrentTime` event cadence. YouTube embeds use native `start` and `end` parameters. Instagram embeds display the fragment and require manual seeking. Timed direct MP4 links loop through the browser video element. Viewers can switch between the fragment and full video; untimed TikTok and YouTube embeds retain their existing behavior.

Only external links and numeric ranges are saved. Mapify does not download, proxy, transcode, or store video files. Missing video URLs are stored as empty strings and exposed through the API as `null`. See `Back/MapifyBackend/API_DOCUMENTATION.md` for content and timecode validation rules.

## Constructor and frontend tests

The PWA constructor and admin moderation editor share `Front/shared`. Layouts and icons come from `/api/reference` and immutable backend asset URLs. Operators without artwork use initials with a nullable sketch `assetId`. Sketches are typed schema 1 documents in source-layout pixels, with explicit strategy side and visual operator roles independent of filter relations. Both editors provide point-anchored 100–400% map zoom with left-drag background panning, element selection and dragging, persisted operator sizing, and separate deletion. Moderators can add operators and notes to pending and published sketches; public strategy details render the persisted document read-only.

Opened strategy JSON remains available offline, but full sketch-media caching is not implemented. Missing or unavailable images show readable fallbacks.

Frontend checks:

```bash
cd Front/Mapify-pwa
npm run lint && npm run type-check && npm run test:unit && npm run build
npx playwright install chromium
npm run test:e2e

cd ../Admin-panel/admin-panel
npm run test:unit && npm run build
npx playwright install chromium
npm run test:e2e
```

The browser suites start isolated Vite servers and mock API responses. CI runs both suites plus shared unit tests, lint, type-checking, and production builds.

- `Front/Mapify-pwa/docs/CONSTRUCTOR.md` — frontend schema, scaling, drafts, submission/moderation, and offline-media limitation

## Constructor API documentation

Public strategy/category submission bodies are limited to 512 KiB, with `413 Payload Too Large` above that limit. Strategy submissions accept at most 64 category IDs and 64 operator IDs; larger arrays return `400 Bad Request` before relation processing. Existing sketch validation and per-IP submission rate limits also apply.

- `Back/MapifyBackend/API_DOCUMENTATION.md` — complete HTTP contracts
- `Back/MapifyBackend/docs/SKETCH_SCHEMA_V1.md` — typed sketch JSON, pixel coordinates, and limits
- `Back/MapifyBackend/docs/MEDIA.md` — uploads, asset URLs, defaults, and media storage
- `Back/MapifyBackend/docs/MIGRATIONS.md` — schema upgrades and initialization

Backend sketch rendering, image composition, PNG/SVG export, and Discord/Telegram sketch rendering are not implemented.

## Repository structure

```text
Back/MapifyBackend/       # ASP.NET Core API and integration tests
Front/Admin-panel/        # Admin panel (application in admin-panel/ subfolder)
Front/shared/             # Shared schema 1 canvas, coordinate utilities, and Node tests
Front/Mapify-pwa/         # Public strategy library and PWA
Front/Discord/            # Discord bot (configured separately)
Front/Telegram/           # Telegram bot Compose service
docker-compose.yaml       # Development backend, frontends, Telegram bot, and test profile
docker-compose.production.yaml # Caddy, backend, persistent data, and optional Tunnel
deployment/               # Production smoke, backup, restore, and fixture tests
docs/PRODUCTION.md        # Production operations guide
```

Component-specific guidance is in the corresponding `AGENTS.md` and application README files.

## Authors

- **Dmytro Osipov** ([@SlpPan4](https://github.com/SlpPan4)) — backend, admin panel, public PWA, DevOps
- Telegram and Discord bots — see [contributors](https://github.com/SlpPan4/Mapify/graphs/contributors)

License: [MIT](LICENSE)
