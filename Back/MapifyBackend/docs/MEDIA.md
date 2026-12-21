# Media storage and repository defaults

The backend owns image metadata and content. Clients use database asset IDs and returned content URLs; they never construct physical paths or rely on filenames.

## Runtime storage

`Media:Root` (`Media__Root`) selects the writable media directory. The local default is `media` below the application output directory. Docker Compose sets `/app/data/media`, beside `/app/data/database.db` on the `backend-data` volume.

Database rows in `media_assets` contain the stable ID and asset key, kind, origin, storage key, original filename, MIME type, byte size, pixel dimensions, optional source URL, and creation timestamp. Kinds are `map_layout`, `operator_icon`, `gadget_icon`, and the forward-compatible metadata kind `shared_icon`. Origins are `repository_default` and `admin_upload`.

Directory names group files for people inspecting the volume. Application behavior is driven by metadata. Upload storage names use random IDs, and storage-key resolution rejects rooted paths and traversal outside the configured root. There is no directory-listing or arbitrary-file endpoint.

Uploaded and default assets are immutable application resources. Replacing an icon or activating a layout creates a new asset and updates only the relevant current reference. Old content remains available. Foreign keys restrict deletion of referenced assets, and the API intentionally has no asset-delete operation.

## Upload configuration

| Setting | Docker environment variable | Default |
| --- | --- | --- |
| `Media:Root` | `Media__Root` | `/app/data/media` in Compose |
| `Media:MaxFileBytes` | `Media__MaxFileBytes` | `10485760` (10 MiB) |
| `Media:MaxWidth` | `Media__MaxWidth` | `8192` |
| `Media:MaxHeight` | `Media__MaxHeight` | `8192` |
| `Media:LayoutCanvasWidth` | `Media__LayoutCanvasWidth` | `1280` |
| `Media:LayoutCanvasHeight` | `Media__LayoutCanvasHeight` | `840` |

Multipart uploads accept PNG, JPEG, and WebP. SkiaSharp decodes the actual content; extensions and declared MIME types are not proof of format. SVG and other formats are rejected. Files must be non-empty and within the byte and dimension limits. Layouts must exactly match the configured standard canvas. Original names must be simple relative filenames; rooted or traversal-like names are rejected.

Changing the standard canvas affects later uploads. It does not change existing layouts or sketches. A failed database write removes the newly written upload where possible, and existing references are preserved.

## Admin and public APIs

All uploads are `multipart/form-data` with one `file` field and require `X-Api-Key`.

| Route | Behavior |
| --- | --- |
| `POST /api/admin/maps/{id}/layout` | Creates the next layout version and makes it active. Returns `201` with asset and layout metadata. |
| `POST /api/admin/operators/{id}/icon` | Uploads an operator icon and updates the current operator reference. |
| `POST /api/admin/operators/{id}/gadget-icon` | Uploads a gadget icon and updates the current gadget reference. |
| `GET /api/assets/{id}/content` | Publicly returns immutable content with its stored MIME type, ETag, range support, and `Cache-Control: public, max-age=31536000, immutable`. |

`GET /api/reference` returns each map's `activeLayout` (or null) and each operator's `iconAssetId`, `gadgetAssetId`, `iconUrl`, and `gadgetIconUrl`. Layout metadata includes `id`, `version`, `width`, `height`, and `contentUrl`.

## Map layout versions

`map_id + version` is unique, and a partial unique index allows only one active layout per map. An uploaded layout becomes active in the same transaction that deactivates its predecessor. Inactive layouts remain readable for existing sketches. Activating a layout never rewrites a sketch's `layoutId` or canvas.

## Repository-provided defaults

Defaults live in the backend build context:

```text
MapifyBackend/Assets/Defaults/
├── manifest.json
├── maps/
├── operators/
└── shared/
```

Only directories with actual assets need to exist. `manifest.json` is schema version 1. Each entry has a stable `key`, `kind`, repository-relative `path`, actual `width` and `height`, and association fields where applicable:

- `map` and positive `layoutVersion` for a map layout;
- `operator` for an operator or gadget icon;
- optional `sourceUrl` only when known. Do not invent source URLs or attribution.

The current set contains only `map.bank.layout.v1`, the 1280×840 PNG moved from the existing PWA Bank image. No source URL or attribution was known, so neither is asserted. No additional map or operator artwork is fabricated.

The project file copies defaults into build output, and Docker publishes them with the backend. Startup reads and decodes each manifest file, verifies its dimensions, and imports missing metadata and files in the initialization transaction.

Import behavior is idempotent:

- Stable asset keys and map/version uniqueness prevent duplicate rows.
- Missing default files are restored without overwriting admin-uploaded files.
- An existing default layout is left inactive when an administrator has selected another layout.
- A new default layout activates only if its map has no active layout.
- Default operator links fill only null icon slots and never replace custom icons.
- Existing sketches keep their original asset and layout IDs.

### Add a new default asset

1. Add the image below `Assets/Defaults/maps`, `operators`, or `shared`.
2. Add a manifest entry with a new permanent key, actual dimensions, and the applicable map/operator and version fields.
3. Include a verified `sourceUrl` or omit it. Keep attribution factual.
4. Do not reuse a key for different content. Use a new layout version for a changed map canvas.
5. Run the backend tests and start with an empty temporary database to verify automatic import and reference metadata.

## Backup and relocation

Back up `/app/data` as one unit: the SQLite database refers to files below `media/`, and sketches refer to their metadata. Stop the backend for a straightforward consistent copy, or coordinate a SQLite online backup with the media copy. Restore the directory together, then start the backend with the same paths. To use another mount, update `ConnectionStrings__Default` and `Media__Root` together.

Backend rendering, completed-sketch PNG/SVG export, and bot rendering are intentionally outside the media system.
