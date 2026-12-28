# Mapify Admin Panel — Agent Guide

This guide covers the Vue 3 administration frontend. Follow the actual repository contracts and the backend documentation rather than assuming routes or dependencies.

## Overview and stack

The application moderates strategy/category submissions and manages public strategies, categories, operators, maps, bombsites, constructor sketches, and map/operator media. It is a Vue 3 Composition API SPA built with Vite 8 and Tailwind CSS 4, using `<script setup>` and Vue Router. State is local to components/composables; there is no Pinia/Vuex.

The working application is `Front/Admin-panel/admin-panel/`. The backend is `Back/MapifyBackend/`. Shared constructor code is `Front/shared/`; both frontends must use its schema, coordinate conversion, and renderer so editing semantics cannot diverge.

## Structure

```text
Front/Admin-panel/
├── AGENTS.md
├── DOCKERFILE
└── admin-panel/
    ├── e2e/                         # Playwright API fixtures and interaction tests
    ├── playwright.config.js
    ├── src/
    │   ├── api/                     # Fetch/XHR clients grouped by domain
    │   ├── components/              # Forms, media uploads, sketch moderation
    │   ├── composables/useToast.js
    │   ├── router/index.js
    │   ├── views/                   # Dashboard, pending, strategies, maps, operators
    │   ├── App.vue
    │   └── style.css
    ├── vite.config.js
    └── package.json
Front/shared/
├── SketchCanvas.vue                 # Responsive read-only/editor canvas
├── sketch.js                        # Schema 1, stable IDs, pixels, asset URLs
├── sketch.d.ts
├── sketch.test.js
├── video.js                         # Timecode parsing, timed embed URLs, TikTok fragment state
├── video.d.ts
└── video.test.js
```

## Commands

Run from `Front/Admin-panel/admin-panel`:

```bash
npm install
npm run dev
npm run test:unit
npm run build
npx playwright install chromium
npm run test:e2e
```

Playwright starts its own Vite server on port 5174 and mocks backend responses. Run the unit tests, production build, and browser suite before committing changes to these flows. CI runs all three. Test reports/results, dependencies, builds, environment files, and runtime media must not be committed.

Keep the locked Vite development server patched because production administration runs it on the administrator's computer. Verify dependency updates with `npm audit` and `npm audit --omit=dev`; both currently report zero findings.

## API and authentication

All HTTP calls belong in `src/api/*.js`, not directly in components. `client.js` uses `VITE_API_BASE_URL` (development default `http://localhost:5000/`) and attaches `X-Api-Key` from `VITE_API_KEY` to JSON and multipart requests. Relative asset URLs resolve against the configured backend origin. Reusable components must not hardcode localhost.

Strategy and submission `side` always comes explicitly from the API. Do not infer it from categories/operators. Strategy create includes `side` and both relation arrays. Edit uses one coherent `PATCH` with `side`, `categoryIds`, and `operatorIds`; the sketch remains unchanged unless the dedicated sketch endpoint is called.

Sketch saves use:

- `PUT /api/submissions/admin/strats/{id}/sketch`
- `PUT /api/strats/{id}/sketch`

Media uploads use multipart `file` fields:

- `POST /api/admin/maps/{id}/layout`
- `POST /api/admin/operators/{id}/icon`
- `POST /api/admin/operators/{id}/gadget-icon`

See `Back/MapifyBackend/API_DOCUMENTATION.md`, `docs/SKETCH_SCHEMA_V1.md`, and `docs/MEDIA.md` for authoritative contracts.

## Constructor and uploads

The moderator supports pending and published sketches: the **Add element** menu inserts filtered operators or notes, and the editor supports point-anchored 100–400% map zoom with left-drag background panning, select, drag/move, operator scale editing, note editing, individual deletion, confirmed whole-sketch clearing, save, and cancel. Use the shared renderer/editor utilities for any extension. Documents are schema 1 with one discriminated `elements` union and source-layout pixel coordinates. Operators without icons use nullable `assetId` and initials; visual operator roles never join strategy filter relations.

Map rows show active layout version/dimensions and replacement upload state. Operator editing offers icon/gadget uploads while preserving unrelated fields on errors. Upload success refreshes reference data. Old assets remain on the backend; no layout-history or generic media-library UI exists.

The reference endpoint supplies only active layout metadata. An older sketch retains its canvas/elements but shows the shared missing-layout fallback when its inactive layout URL cannot be resolved. See `Front/Mapify-pwa/docs/CONSTRUCTOR.md` for the shared behavior.

## UI and coding conventions

- Preserve the existing dark theme, Tailwind utility styling, and inline Heroicons.
- Use `useToast()` for success/error notifications and dedicated field errors for upload state.
- Use local `ref`/`computed` state; do not add a state framework without a separate requirement.
- Add routes in `src/router/index.js` and route-level components under `views/`.
- Keep source, identifiers, tests, UI text, comments, and documentation in English.
- Do not add PNG/SVG generation, bot rendering, additional drawing tools, or unrelated redesign work to this feature.

## Docker

From the repository root, `docker compose up --build backend admin-panel` starts the API and panel on ports 5000 and 5173. Compose uses `Front` as build context and preserves the repository directory layout under `/app/Front`, so the Vite `@shared` alias resolves identically on the host and in the container. The application directory is mounted for hot reload and its `node_modules` directory is an anonymous volume. `VITE_API_BASE_URL=http://localhost:5000` is intentional because the browser calls the published backend port.

Admin API keys embedded in a Vite bundle are development protection, not user authentication or a secret-management boundary. Never commit `.env`, credentials, uploaded runtime media, or databases.

The production Compose stack intentionally excludes this panel. For production administration, keep it on the administrator's computer, connect through `ssh -N -L 5000:127.0.0.1:5000 user@server`, set `VITE_API_BASE_URL=http://localhost:5000`, and use the exact local origin allowed by `CORS_ADMIN_ORIGIN`. Public production admin hosting is unsupported. See the repository root `docs/PRODUCTION.md`.
