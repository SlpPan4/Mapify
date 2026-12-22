# Mapify admin panel

Vue 3, Vite, and Tailwind CSS administration interface for strategy submissions, public strategies, reference data, constructor sketches, and media uploads.

## Development

Use Node.js 22 and the Mapify backend. From this directory:

```sh
npm install
npm run dev
```

The server listens on `http://localhost:5173`. `VITE_API_BASE_URL` selects the backend and defaults to `http://localhost:5000/`. `VITE_API_KEY` supplies the existing `X-Api-Key` admin authentication header. Copy `.env.example` for local configuration; do not commit environment files. Changing Vite configuration requires a server restart.

The separately hosted panel resolves relative asset content URLs against `VITE_API_BASE_URL`, so backend layouts and icons work without hardcoded component URLs.

## Sketch moderation

Pending strategy details and public strategy details render the persisted schema 1 sketch. **Edit sketch** enables the shared editor from `Front/shared`:

- use **Add element** to choose Operators or Note, filter alphabetically grouped operators by name, select a role, and insert the element;
- operators without uploaded artwork are inserted as initials-only placeholders with `assetId: null`;
- use the 100–400% map zoom controls: wheel zoom follows the pointer, buttons use the last map point or viewport center, and left-dragging the background pans without changing stored coordinates;
- select an element on the canvas or in the element list;
- drag it to a new source-pixel position;
- resize a selected operator with the persisted schema 1 `scale` slider;
- select a note to edit its plain text;
- delete one selected element;
- confirm **Clear whole sketch** to stage a complete clear;
- **Save sketch** to persist the pending or published document, or **Cancel** to discard unsaved edits.

Pending saves use `PUT /api/submissions/admin/strats/{id}/sketch`; published saves use `PUT /api/strats/{id}/sketch`. Approval subsequently copies the moderated pending document to the public strategy. Coordinate conversion, missing-image fallbacks, role styling, scale, and rotation use the same shared renderer as the PWA.

## Side and relation updates

Lists, details, pending submissions, and forms use the explicit `side` returned by the API. Create sends `side`, `categoryIds`, `operatorIds`, and `sketch: null` with the strategy fields. Edit uses `PATCH` with `side` and both relation arrays in one request, leaving the existing sketch unchanged. Changing side clears incompatible selected relations before saving.

## Asset uploads

On **Maps**, each row shows the active layout version and dimensions, current artwork, and a multipart layout upload. Successful uploads activate the returned version and refresh `/api/reference`. The backend preserves old assets for existing sketches; no layout-history interface is provided.

On **Operators**, edit an operator to upload or replace its icon or gadget icon. Existing artwork and absence/failure fallbacks remain visible. Both uploads use multipart `file` fields and the same admin API key. Progress, success, and backend errors appear next to their field; errors do not reset unrelated operator form values.

Routes:

- `POST /api/admin/maps/{id}/layout`
- `POST /api/admin/operators/{id}/icon`
- `POST /api/admin/operators/{id}/gadget-icon`

PNG, JPEG, and WebP support and size/dimension limits are enforced by the backend. Uploaded runtime media must stay out of Git.

## Checks

```sh
npm run test:unit  # shared schema, IDs, coordinates, and asset URL tests
npm run build
npx playwright install chromium
npm run test:e2e   # starts an isolated Vite server with mocked API responses
```

The Playwright suite exercises explicit sides, coherent updates, pending and published moderation, destructive-action confirmation, multipart uploads, and error-state preservation. Reports and test results are ignored by Git. CI runs these checks automatically.

## Docker

From the repository root:

```sh
docker compose build admin-panel
docker compose up backend admin-panel
```

Compose uses `Front` as the build context so the image contains both the application and `Front/shared`. The app directory is mounted for hot reload, and dependencies remain in a container volume. The panel is available at `http://localhost:5173`.

See `Front/Mapify-pwa/docs/CONSTRUCTOR.md` for the document contract, scaling, drafts, and offline-media limitation. PNG/SVG generation, bot rendering, additional drawing tools, layout-history UI, and a general media library are deferred.
