# Mapify PWA

The public Mapify web app: a Rainbow Six Siege strategy library built with Vue 3, TypeScript, Pinia and vue-router. Installable as a PWA; strategies you fully open are kept on your device for offline use.

## Requirements

- Node.js `^22.18.0 || >=24.12.0`
- The Mapify backend running on `http://localhost:5000` (or reachable via the `VITE_API_PROXY_TARGET` env var)

## Development

```sh
npm install
npm run dev
```

The dev server runs on `http://localhost:5173` and proxies `/api/...` to `http://localhost:5000`. Override the proxy target with the `VITE_API_PROXY_TARGET` environment variable. The service worker is enabled in dev mode, so PWA behavior can be checked without a production build.

## Build and preview

```sh
npm run build      # type-check + production build into dist/
npm run preview    # serves dist/ on http://localhost:4173 (also proxies /api)
```

## Lint

```sh
npm run lint
```

## Docker

From the `Mapify/` directory:

```sh
docker compose build pwa
docker compose up backend pwa
```

The app is then available on `http://localhost:4173`. The container builds the production bundle and serves it with `vite preview`; `VITE_API_PROXY_TARGET=http://backend:5000` (set in `docker-compose.yaml`) routes API calls to the backend service over the compose network.

## Notes

- End-to-end tests use Playwright: `npm run test:e2e` (requires `npx playwright install` and a running app).
- All API calls go through `src/api/client.ts`; offline copies of strategies live in IndexedDB (`src/offline/db.ts`).
- Initial data loading makes two requests: `GET /api/reference` (all maps with bombsites, categories, and operators in one payload) and `GET /api/strats/summary` (enriched strategy summaries used for filtering and map counts). On Home, once a map is picked, the grid collapses into a compact summary with a **Change map** action, secondary filters (bombsite, category, operator, search) are tucked under **More filters**, and the main nav keeps Home, Library, and Submit plus an accessible menu for Offline. Constructor is not listed in navigation, but `/constructor` remains directly routable and its functionality is unchanged.
- Strategy submissions require an absolute `http://` or `https://` video URL. The public form uses `type="url"`, a full HTTPS placeholder, and client-side validation; the backend remains authoritative. YouTube, TikTok, Instagram, and direct HTTP(S) video links are supported.
