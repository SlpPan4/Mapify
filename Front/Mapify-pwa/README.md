# Mapify PWA

The public Mapify web app: a Rainbow Six Siege strategy library and asset-driven strategy constructor built with Vue 3, TypeScript, Pinia, and vue-router. Installable as a PWA; fully opened strategies are kept on the device for offline reading.

## Requirements

- Node.js `^22.18.0 || >=24.12.0`
- The Mapify backend, normally on `http://localhost:5000`

## Development

```sh
npm install
npm run dev
```

The dev server runs on `http://localhost:5173` and proxies `/api/...` to `http://localhost:5000`. Override the target with `VITE_API_PROXY_TARGET`. The service worker is enabled in development, so PWA behavior can be checked without a production build.

Initial data comes from `GET /api/reference` and `GET /api/strats/summary`. The reference response supplies maps/bombsites, explicit-side categories and operators, active map-layout metadata, and operator artwork URLs. Constructor layouts and icons are loaded from those backend URLs rather than frontend map paths. A missing active layout blocks drawing but still permits a sketch-less submission.

## Constructor and public sketches

Open the constructor from the **Open strategy constructor** button on the Submit page or the **Constructor** item in the compact navigation menu. It supports an official map, bombsite, explicit strategy side, operator icons, and notes. Map zoom controls enlarge the scrollable layout from 100% to 400%, with mouse-wheel zoom anchored to the pointer and button zoom anchored to the last map point or viewport center. Left-dragging the background pans the enlarged map without creating an element. Placed elements can be selected and dragged; operators have a persisted size control, and a separate button deletes the selected element. Schema 1 stores a typed `sketch` with source-layout pixel coordinates and one discriminated `elements` array. Stable element IDs support editing and deletion. Operators without uploaded artwork can be placed as initials-only placeholders with `assetId: null`. Visual operator roles are independent of the explicit side and filter `operatorIds`.

The pre-submission review displays the sketch, filter categories, and filter operators. Submission sends a JSON `sketch` object or `null`, displays server validation errors, and resets the local draft only after acceptance. Approved strategy details render the returned persisted sketch read-only, including roles, scale, rotation, and plain-text notes.

See [docs/CONSTRUCTOR.md](docs/CONSTRUCTOR.md) for pixel conversion, shared renderer behavior, schema/draft handling, moderation, and asset resolution.

Drafts live in versioned localStorage; incompatible percentage-based sketches are discarded without crashing. Opened public strategy JSON, including the sketch, is stored in IndexedDB. **Full offline media caching is not implemented:** unavailable layout/operator images show a readable fallback instead of a broken viewer.

## Checks

```sh
npm run lint
npm run type-check
npm run test:unit
npm run build       # type-check + production build into dist/
npx playwright install chromium
npm run test:e2e    # starts its own Vite test server
```

Playwright covers desktop/mobile constructor placement, reference-driven media, missing assets, stable IDs, exact submission payloads, accepted-only reset, public read-only rendering, and the existing library/offline/PWA flows. Shared Node tests cover schema validation and pixel conversion. Reports and test results are ignored by Git.

## Production preview

```sh
npm run preview
```

The preview server runs on `http://localhost:4173` and also proxies `/api`.

## Docker

From the repository root:

```sh
docker compose build pwa
docker compose up backend pwa
```

The app is available on `http://localhost:4173`. Compose uses `Front` as the build context to include the shared sketch renderer alongside this application. The production bundle is served with `vite preview`; `VITE_API_PROXY_TARGET=http://backend:5000` routes API calls over the Compose network.

## Deferred work

Finished PNG/SVG generation, backend or bot sketch rendering, arrows, vision cones, gadget elements, other constructor tools, full offline media caching, and production strategy seed content are outside this implementation.
