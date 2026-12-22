# Asset-driven strategy constructor

The PWA constructor and the admin moderator use `Front/shared/SketchCanvas.vue` and the utilities in `Front/shared/sketch.js`. Both Vite roots alias `@shared` to this directory. Users can open the constructor through **Open strategy constructor** on the Submit page or **Constructor** in the compact navigation menu.

## Reference assets

`GET /api/reference` supplies official maps, bombsites, categories, operators, and each map's `activeLayout`. A layout supplies its ID, source width and height, and `contentUrl`. Operator `iconUrl` supplies palette artwork; initials appear when the URL is absent. Operators without `iconAssetId` can be placed as initials-only placeholders with `assetId: null`. Friendly, enemy, and neutral roles apply to artwork and placeholders alike.

The PWA requests relative asset URLs through its `/api` proxy. It does not load repository files such as `public/maps/<mapId>.png` at runtime. A map without an active layout displays **Layout for this map is not available yet**, disables drawing, and retains sketch-less submission.

## Schema 1 documents

A draft and submission contain one `sketch` object or `null`. The object has `schemaVersion: 1`, `layoutId`, `canvas: { width, height }`, and a single `elements` array. The array is a discriminated union:

- `operator`: stable `id`, `type: "operator"`, `operatorId`, nullable immutable `assetId`, point coordinates, optional `role`, `scale`, and `rotation`. A null asset ID denotes an initials placeholder.
- `note`: stable `id`, `type: "note"`, point coordinates, and plain-text `text`.

Browser-generated UUID-based IDs remain attached while elements move or their notes change. Only `schemaVersion: 1` is accepted. Old drafts using parallel `operators` and `notes` arrays or percentage coordinates are discarded during restoration; malformed storage does not prevent application startup.

Sketch operator roles (`friendly`, `enemy`, `neutral`) are visual metadata. Operators from either game side can appear in the same document. They do not join `operatorIds` and do not determine the explicit strategy `side`; category and operator filter relations must match that side.

## Pixel coordinates and responsive rendering

All persisted positions are source-layout pixels with `(0, 0)` at the top-left. For an event inside the actual image rectangle:

```text
canvasX = (clientX - imageRect.left) * layout.width / imageRect.width
canvasY = (clientY - imageRect.top) * layout.height / imageRect.height
```

The inverse transformation renders elements at the current size. Points are clamped to the inclusive canvas bounds. The shared canvas preserves the layout aspect ratio with `object-fit: contain`; its image rectangle, rather than a padded outer container, is used for pointer conversion. Unit and browser tests cover resizing, desktop/mobile placement, enlarged-map dragging, and horizontal overflow.

In the PWA constructor and admin editor, **Zoom in**, **Zoom out**, and **Reset** change the displayed map from 100% to 400% in 25% steps. Mouse-wheel zoom keeps the source pixel under the pointer stationary. The buttons reuse the last pointed or touched map location when it is visible, and otherwise anchor to the viewport center. At zoom levels above 100%, dragging the background with the left mouse button pans the map; a stationary click still uses the selected placement tool, and dragging an existing element moves only that element. The enlarged canvas stays inside its own scrollable viewport, so it does not stretch the page or crop the layout. Zoom is a view setting and is not saved in the sketch. Pointer conversion uses the enlarged image rectangle, leaving stored source-pixel positions unchanged.

Selecting an existing element switches the PWA from placement to editing. Both applications support dragging and a separate **Delete selected element** action. The operator size slider persists schema 1 `scale`; `1` means 100%, and `rotation` defaults to `0` degrees. Read-only display preserves both values. Notes remain plain text and use the schema's existing layout-independent text sizing. Notes are interpolated as text, never rendered as HTML. Missing layout images produce a readable canvas fallback, and missing operator images produce initials or an operator placeholder.

The reference endpoint exposes active layouts only. If a saved sketch references an older layout, its stored canvas and elements remain available but the frontend cannot resolve that layout's content URL. The shared viewer shows the missing-layout fallback instead of substituting a differently sized active layout.

## Draft, submission, and moderation

The versioned `mapify.draft` localStorage record preserves the constructor fields, filter relations, and typed sketch. Incompatible sketches are discarded safely. Before submission, the review section shows the sketch, selected filter categories, and selected filter operators without an additional confirmation dialog.

`POST /api/submissions/strats` receives JSON with explicit `side` and a typed `sketch` object, or `null` when no sketch exists. The client never serializes the sketch into a nested JSON string. Server validation errors remain visible, and the entire local draft is reset only after a successful response. Approval copies the stored document to the public strategy; the public detail view renders that returned document.

Admin moderators can edit pending and published documents with the shared coordinate semantics. They can zoom the map, select, drag, resize operators, edit notes, delete an individual element, confirm clearing the complete sketch, save, or cancel local edits. Saving uses `PUT /api/submissions/admin/strats/{id}/sketch` or `PUT /api/strats/{id}/sketch`.

## Offline limitation

Opened public strategy JSON, including its sketch, remains in IndexedDB for offline reading. Full offline caching of layouts and operator artwork is intentionally absent. Previously cached browser images may happen to load, but an unavailable image displays the readable fallback; offline media completeness is not guaranteed.

## Deferred work

Finished PNG/SVG generation, backend image composition, Discord/Telegram sketch rendering, arrows, vision cones, gadget elements, other constructor tools, a layout-history interface, a generic media library, and full offline media caching are intentionally deferred.
