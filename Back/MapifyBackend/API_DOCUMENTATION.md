# Mapify Backend API Documentation

Updated: 2026-12-27

Constructor contracts: [sketch schema v1](docs/SKETCH_SCHEMA_V1.md), [media and default assets](docs/MEDIA.md), and [SQLite migrations](docs/MIGRATIONS.md).

Base URL during local development depends on the ASP.NET launch profile, usually `http://localhost:{port}`. All endpoints below are relative to that base URL and return JSON.

## Conventions

- All responses share a single envelope format:

  ```json
  {
    "status": 200,
    "data": { ... },
    "message": "...",
    "error": null
  }
  ```

  - `status` — HTTP status code of the response.
  - `data` — response payload on success; `null` on error.
  - `message` — human-readable summary; present on many success responses and some errors.
  - `error` — error description; `null` on success.

- `side` must be `"Attack"` or `"Defense"`.
- `videoUrl` is optional on strategy create/update/patch/submission. `null`, an empty string, and whitespace are normalized to an empty string in SQLite and returned as JSON `null`. A non-empty value must be an absolute `http` or `https` URL with a host and at most 500 characters. Scheme-less strings, non-URL text, and schemes such as `javascript`, `file`, or `ftp` return `400 Bad Request` before a database write. YouTube, TikTok, Instagram, and direct HTTP(S) video links are accepted.
- Every strategy and submission needs at least one content source: a non-empty video URL, a sketch with at least one element, or a non-blank description. Otherwise the response is `400 Bad Request` with `"Provide a video URL, a sketch, or a non-empty description."`.
- Optional `startSec` and `endSec` identify an independent fragment of an external video, so multiple strategies can share one URL with different ranges. `startSec` must be finite and at least `0`; `endSec` must be finite, greater than `0`, and strictly greater than `startSec ?? 0`. Either boundary may be supplied alone. Timecodes require a video URL. Approval validates and copies the pending range together with the other strategy data.
- On PATCH, omitted `videoUrl`, `startSec`, and `endSec` properties preserve their stored values. Explicit `null` clears the corresponding field; an empty or whitespace `videoUrl` also clears the video. Validation uses the effective merged values, including the content invariant and timecode coupling.
- Create endpoints return `201 Created` with a `Location` header and the created resource ID in `data`.

## Authentication

Admin routes and all mutating requests are protected by an API key, sent in the `X-Api-Key` header:

- **Protected:** everything under `/api/submissions/admin/...` and `/api/admin/...` (all methods), and all POST/PUT/PATCH/DELETE requests to `/api/strats`, `/api/categories`, `/api/operators`.
- **Public:** all GET requests, including `/api/assets/{id}/content`, `POST /api/submissions/strats` and `POST /api/submissions/categories` (user submissions), and CORS preflight (OPTIONS).
- Missing or wrong key → `401 Unauthorized` with the standard error envelope.
- The key comes from the `AdminApi:Key` configuration value (usually supplied as the `AdminApi__Key` environment variable). In Development it defaults to the public dev key `mapify-dev-admin-key` (see `appsettings.Development.json`). Outside Development the app refuses to start unless a unique key is provided.

- Public frontend submission endpoints should use `/api/submissions/...`, not the direct `/api/strats` or `/api/categories` create endpoints.
- Every new strategy and strategy submission requires `side: "Attack"` or `"Defense"`. Missing, lowercase, or otherwise invalid values return `400`; the server never defaults a new record to Attack.
- Selected `categoryIds` and `operatorIds` must match the submitted/stored strategy side. Sketch operators are independent visual elements and may belong to either side.
- Public strategy and category submission bodies are limited to 512 KiB (524,288 bytes). Larger requests return `413 Payload Too Large` before JSON deserialization. Public strategy submissions accept at most 64 category IDs and 64 operator IDs; larger arrays return `400 Bad Request` before relation lookups.

## Data Shapes

### Strat

```json
{
  "id": 1,
  "name": "Cool Ash Rush",
  "videoUrl": "https://www.youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "mapId": 7,
  "description": "",
  "bombsiteId": 31,
  "side": "Attack",
  "sketch": null
}
```

`bombsiteId` is `null` when the strat is not tagged with a bombsite. `side` may be null only on an unresolved legacy record. `sketch` is a typed schema 1 object or null; see [Sketch schema v1](docs/SKETCH_SCHEMA_V1.md).

### Strat Detail

Returned by `GET /api/strats/{id}`. Includes the related map, bombsite, categories, and operators.

```json
{
  "id": 1,
  "name": "Cool Ash Rush",
  "videoUrl": "https://www.youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "description": "",
  "map": {
    "id": 7,
    "name": "Coastline"
  },
  "bombsite": {
    "id": 31,
    "mapId": 7,
    "name": "Site A"
  },
  "side": "Attack",
  "sketch": null,
  "categories": [
    {
      "id": 1,
      "name": "Rush",
      "side": "Attack"
    }
  ],
  "operators": [
    {
      "id": 1,
      "name": "Ash",
      "side": "Attack"
    }
  ]
}
```

### Map

```json
{
  "id": 1,
  "name": "Oregon"
}
```

`GET /api/maps/{id}` additionally includes the map's bombsites:

```json
{
  "id": 1,
  "name": "Oregon",
  "bombsites": [
    {
      "id": 1,
      "mapId": 1,
      "name": "Site A"
    }
  ]
}
```

### Bombsite

```json
{
  "id": 1,
  "mapId": 1,
  "name": "Site A"
}
```

Every map is seeded with the bombsites `Site A`, `Site B`, `Site C`, `Site D`, and `All`.

### Category

```json
{
  "id": 1,
  "name": "Rush",
  "side": "Attack"
}
```

### Operator

```json
{
  "id": 1,
  "name": "Ash",
  "side": "Attack",
  "iconAssetId": 31,
  "gadgetAssetId": 32,
  "iconUrl": "/api/assets/31/content",
  "gadgetIconUrl": "/api/assets/32/content"
}
```

Asset IDs and URLs are null until the corresponding icon is uploaded. Clients consume the returned URLs and do not construct storage filenames.

### Strat Submission

```json
{
  "id": 1,
  "name": "Oregon attic execute",
  "videoUrl": "https://youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "mapId": 1,
  "bombsiteId": 3,
  "description": "Open attic wall and plant behind half wall.",
  "side": "Attack",
  "sketch": null,
  "submittedAt": "2026-06-30T12:00:00",
  "categoryIds": [1, 2],
  "operatorIds": [1, 4]
}
```

`bombsiteId` is optional and `null` when the submission is not tagged with a bombsite.

### Category Submission

```json
{
  "id": 1,
  "name": "Shield clear",
  "side": "Attack",
  "submittedAt": "2026-06-30T12:00:00"
}
```

## Strats

Base route: `/api/strats`

### Get All Strats

`GET /api/strats`

Optional query parameters (can be combined):

- `name` — case-insensitive substring match on strategy name.
- `mapId` — filter by map ID.
- `categoryId` — filter by assigned category ID.
- `operatorId` — filter by assigned operator ID.

Example: `GET /api/strats?name=Ash&mapId=7`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "mapId": 7,
      "description": "",
      "bombsiteId": 31
    }
  ],
  "message": null,
  "error": null
}
```

### Get Strat By ID

`GET /api/strats/{id}`

Returns the full strategy details including map, bombsite, categories, and operators.

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Cool Ash Rush",
    "videoUrl": "https://www.youtube.com/watch?v=example",
    "startSec": 12.5,
    "endSec": 27,
    "description": "",
    "map": {
      "id": 7,
      "name": "Coastline"
    },
    "bombsite": {
      "id": 31,
      "mapId": 7,
      "name": "Site A"
    },
    "categories": [
      {
        "id": 1,
        "name": "Rush",
        "side": "Attack"
      }
    ],
    "operators": [
      {
        "id": 1,
        "name": "Ash",
        "side": "Attack"
      }
    ]
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strat by ID 999 was not found"
}
```

### Get Strats Summary

`GET /api/strats/summary`

Returns all strategies enriched with their map, bombsite, stored side, categories, and operators. Useful for list views in the admin panel.

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "description": "",
      "map": {
        "id": 7,
        "name": "Coastline"
      },
      "bombsite": {
        "id": 31,
        "mapId": 7,
        "name": "Site A"
      },
      "side": "Attack",
      "categories": [
        {
          "id": 1,
          "name": "Rush",
          "side": "Attack"
        }
      ],
      "operators": [
        {
          "id": 1,
          "name": "Ash",
          "side": "Attack"
        }
      ]
    }
  ],
  "message": null,
  "error": null
}
```

### Create Strat Directly

`POST /api/strats`

Use this only for trusted/internal tools. Public user submissions should go through `/api/submissions/strats`.

Request:

```json
{
  "name": "Oregon rush",
  "videoUrl": "https://youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "mapName": "Oregon",
  "description": "Push through attic and plant behind half wall.",
  "bombsiteId": 1,
  "side": "Attack",
  "categoryIds": [1],
  "operatorIds": [1],
  "sketch": null
}
```

`name`, `mapName`, and `side` are required. `videoUrl`, `startSec`, `endSec`, `description`, `bombsiteId`, relation lists, and `sketch` are optional, subject to the content and timecode rules above. A supplied bombsite must belong to the map. Supplied category/operator lists are saved transactionally with side and must match it; omitted lists are empty on create.

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "stratId": 4
  },
  "message": "Strategy added!",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Name is required"
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "No map by the name Oregon"
}
```

### Update Strat

`PUT /api/strats/{id}`

Fully replaces an existing strategy. `name`, `mapName`, and `side` are required; video and timecodes follow the optional content rules above. Side and any supplied relation replacements are validated and saved in one transaction. Omitted relation lists preserve existing relations, but the update is rejected if they would conflict with a new side. `sketch` replaces the document and may be null to clear it.

Request:

```json
{
  "name": "Oregon rush",
  "videoUrl": "https://youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "mapName": "Oregon",
  "description": "Updated description",
  "bombsiteId": 1,
  "side": "Attack",
  "categoryIds": [1],
  "operatorIds": [1],
  "sketch": null
}
```

`bombsiteId` may be `null` to clear the bombsite; when set, it must belong to the strat's map. Relation lists may be supplied to replace or clear relations. An existing sketch must remain valid if the map changes.

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Strategy updated!",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strat by ID 999 was not found"
}
```

### Patch Strat

`PATCH /api/strats/{id}`

Partially updates an existing strategy. Only provided fields are changed. Omitted `videoUrl` and timecode fields preserve their stored values; explicit `null` clears them, and a blank video string clears the video. Clearing a timed video also requires clearing both timecodes. If `mapName` changes the map and `bombsiteId` is omitted, the previous bombsite is cleared; patching the same map preserves it. A provided `bombsiteId` must belong to the resulting map. Side and supplied relation replacements are saved transactionally and must remain consistent. A non-null `sketch` replaces the document; omitted or null leaves it unchanged. Use the sketch endpoint to clear explicitly.

Request:

```json
{
  "description": "Updated description only"
}
```

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Strategy updated!",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strat by ID 999 was not found"
}
```

### Replace or Clear Published Sketch

`PUT /api/strats/{id}/sketch`

Requires the API key. The sketch is validated against the strategy's current map. Returns `200 OK` on success, `400 Bad Request` for an invalid document, and `404 Not Found` for an unknown strategy.

```json
{
  "sketch": {
    "schemaVersion": 1,
    "layoutId": 1,
    "canvas": { "width": 1280, "height": 840 },
    "elements": []
  }
}
```

Send `{ "sketch": null }` to clear. See [Sketch schema v1](docs/SKETCH_SCHEMA_V1.md) for elements and limits.

### Delete Strat

`DELETE /api/strats/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Strategy deleted!",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strat by ID 999 was not found"
}
```

### Assign Strat To Category

`POST /api/strats/assign/strat/{stratId}/category/{categoryId}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Strat assigned",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "No category by id 999"
}
```

### Remove Category From Strat

`DELETE /api/strats/{stratId}/categories/{categoryId}`

Removes a category assignment from a strategy.

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Category removed from strat",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category assignment not found"
}
```

### Get Strats By Category

`GET /api/strats/category/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "mapId": 7,
      "description": "",
      "bombsiteId": 31
    }
  ],
  "message": null,
  "error": null
}
```

An existing category with no strategy assignments returns `200 OK` with `"data": []`.

Response `404 Not Found` when the category does not exist:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category by id 999 was not found"
}
```

### Get Strats By Map

`GET /api/strats/bymap/{id}`

Returns all strategies for a map.

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "mapId": 7,
      "description": "",
      "bombsiteId": 31
    }
  ],
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "No strats found in map 999"
}
```

### Get Strats By Operator

`GET /api/strats/byoperator/{id}`

Returns all strategies that use a specific operator.

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "mapId": 7,
      "description": "",
      "bombsiteId": 31
    }
  ],
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "No strats found by operator 999"
}
```

### Get Map By ID

`GET /api/strats/maps/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Oregon"
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Map by id 999 not found"
}
```

### Get Map ID By Name

`GET /api/strats/maps/byname/{mapName}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": 1,
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "No maps found with such name Unknown"
}
```

## Maps

Base route: `/api/maps`

### Get All Maps

`GET /api/maps`

Returns every map in the system.

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Oregon"
    },
    {
      "id": 2,
      "name": "Bank"
    }
  ],
  "message": null,
  "error": null
}
```

### Get Map By ID

`GET /api/maps/{id}`

Returns the map including all of its bombsites.

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Oregon",
    "bombsites": [
      {
        "id": 1,
        "mapId": 1,
        "name": "Site A"
      },
      {
        "id": 2,
        "mapId": 1,
        "name": "Site B"
      }
    ]
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Map by id 999 not found"
}
```

## Reference Data

### Get Combined Reference Data

`GET /api/reference`

Public endpoint (no `X-Api-Key` required). Returns all filter reference data in a single response: every map with its bombsites, all categories, and all operators. This replaces the initial-load sequence of `GET /api/maps` + one `GET /api/maps/{id}` per map + `GET /api/categories` + `GET /api/operators` (previously ~27 requests on a 23-map database).

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "maps": [
      {
        "id": 1,
        "name": "Oregon",
        "bombsites": [
          {
            "id": 1,
            "mapId": 1,
            "name": "Site A"
          }
        ],
        "activeLayout": {
          "id": 12,
          "mapId": 1,
          "version": 2,
          "assetId": 40,
          "width": 1280,
          "height": 840,
          "isActive": true,
          "createdAt": "2026-12-21T10:00:00",
          "contentUrl": "/api/assets/40/content"
        }
      }
    ],
    "categories": [
      {
        "id": 1,
        "name": "Rush",
        "side": "Attack"
      }
    ],
    "operators": [
      {
        "id": 1,
        "name": "Ash",
        "side": "Attack"
      }
    ]
  },
  "message": null,
  "error": null
}
```

`activeLayout` is null when the map has no selected layout. Operators additionally expose `iconAssetId`, `gadgetAssetId`, `iconUrl`, and `gadgetIconUrl`, each nullable. Asset content is publicly available at the returned URL.

Together with `GET /api/strats/summary`, the public PWA loads all data needed for the Home and Library filters in two requests.

## Admin Maps & Bombsites

Base route: `/api/admin/maps`

All endpoints in this section require the `X-Api-Key` header (see [Authentication](#authentication)). Map and bombsite names are normalized (first letter uppercase, rest lowercase).

### Create Map

`POST /api/admin/maps`

Request:

```json
{
  "name": "New Map"
}
```

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "mapId": 24
  },
  "message": "Map added",
  "error": null
}
```

Response `400 Bad Request` — invalid name, or a map with the same name already exists.

### Rename Map

`PUT /api/admin/maps/{id}`

Request:

```json
{
  "name": "Renamed Map"
}
```

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Map updated",
  "error": null
}
```

Response `404 Not Found` when the map does not exist; `400 Bad Request` on invalid or duplicate name.

### Delete Map

`DELETE /api/admin/maps/{id}`

Deletion is blocked while any strats or pending strat submissions still reference the map. The map's bombsites are deleted together with the map.

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Map deleted",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Cannot delete map 7: 1 strat(s) still reference it. Delete or reassign them first."
}
```

Response `404 Not Found` when the map does not exist.

### Add Bombsite

`POST /api/admin/maps/{mapId}/bombsites`

Request:

```json
{
  "name": "Kitchen"
}
```

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "bombsiteId": 116
  },
  "message": "Bombsite added",
  "error": null
}
```

Response `400 Bad Request` — invalid name, or the map already has a bombsite with that name. Response `404 Not Found` when the map does not exist.

### Rename Bombsite

`PUT /api/admin/maps/{mapId}/bombsites/{id}`

Request:

```json
{
  "name": "Garage"
}
```

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Bombsite updated",
  "error": null
}
```

Response `404 Not Found` when the bombsite does not exist or belongs to a different map.

### Delete Bombsite

`DELETE /api/admin/maps/{mapId}/bombsites/{id}`

Strats and pending submissions that reference the bombsite are unlinked (their `bombsiteId` is set to `null`).

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Bombsite deleted",
  "error": null
}
```

Response `404 Not Found` when the bombsite does not exist or belongs to a different map.

## Media Assets and Map Layouts

Upload routes require `X-Api-Key` and `multipart/form-data` with one `file` field. Accepted content is PNG, JPEG, or WebP, verified by decoding rather than trusting extension or MIME headers. SVG is rejected. Defaults are a 10 MiB byte limit and 8192×8192 dimension limit; layouts must be exactly 1280×840. All limits are configurable through `Media:*` / `Media__*` settings.

Invalid content, dimensions, size, or traversal-like filenames return `400 Bad Request`; an unknown map/operator returns `404 Not Found`. Uploaded assets have generated collision-resistant storage names. Replacement preserves old content and references.

### Upload Map Layout

`POST /api/admin/maps/{id}/layout`

Creates the next version, makes it active, and returns `201 Created`. `map_id + version` is unique and only one layout per map is active. Old layouts remain available to old sketches.

```json
{
  "status": 201,
  "data": {
    "asset": {
      "id": 40,
      "assetKey": "upload/generated-id",
      "kind": "map_layout",
      "origin": "admin_upload",
      "storageKey": "uploads/maps/generated-id.png",
      "originalFilename": "layout.png",
      "contentType": "image/png",
      "byteSize": 12345,
      "width": 1280,
      "height": 840,
      "sourceUrl": null,
      "createdAt": "2026-12-21T10:00:00",
      "contentUrl": "/api/assets/40/content"
    },
    "layout": {
      "id": 12,
      "mapId": 3,
      "version": 2,
      "assetId": 40,
      "width": 1280,
      "height": 840,
      "isActive": true,
      "createdAt": "2026-12-21T10:00:00",
      "contentUrl": "/api/assets/40/content"
    }
  },
  "message": "Map layout uploaded",
  "error": null
}
```

### Upload or Replace Operator and Gadget Icons

- `POST /api/admin/operators/{id}/icon`
- `POST /api/admin/operators/{id}/gadget-icon`

Returns `200 OK` with media asset metadata and `contentUrl`. The current operator reference changes; previous assets are not overwritten. Startup default import never replaces these custom choices.

### Get Asset Content

`GET /api/assets/{id}/content`

Public endpoint. Returns image bytes with the stored `Content-Type`, ETag, range support, and `Cache-Control: public, max-age=31536000, immutable`. Unknown IDs or missing content return `404 Not Found`. The endpoint exposes assets by database ID only, with no directory listing or arbitrary path input.

See [MEDIA.md](docs/MEDIA.md) for storage, repository defaults, import behavior, and backup instructions.

## Categories

Base route: `/api/categories`

### Get All Categories

`GET /api/categories`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Rush",
      "side": "Attack"
    }
  ],
  "message": null,
  "error": null
}
```

### Get Category By ID

`GET /api/categories/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Rush",
    "side": "Attack"
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category by ID 999 was not found"
}
```

### Create Category Directly

`POST /api/categories`

Use this only for trusted/internal tools. Public user submissions should go through `/api/submissions/categories`.

Request:

```json
{
  "name": "Shield clear",
  "side": "Attack"
}
```

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "categoryId": 9
  },
  "message": "Category added",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Side must be only 'Attack' or 'Defense'"
}
```

A case-insensitive duplicate name returns `409 Conflict`. Names are trimmed and limited to 100 characters.

### Update Category

`PUT /api/categories/{id}`

Request:

```json
{
  "name": "Renamed category",
  "side": "Attack"
}
```

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Category updated",
  "error": null
}
```

Names are trimmed and case-insensitively unique. Invalid name/side → `400 Bad Request`; missing category → `404 Not Found`; duplicate name → `409 Conflict`.

A used category may be renamed without changing its side. If any public strat or pending strat submission references the category, changing `side` returns `409 Conflict`:

```json
{
  "status": 409,
  "data": null,
  "message": null,
  "error": "Cannot change category side while it is used by a public strat or pending submission"
}
```

If the category is unused, changing either name or side is allowed.

### Delete Category

`DELETE /api/categories/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Category deleted",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category by id 999 was not found"
}
```

Deletion is blocked when the category is referenced by a public strat or pending strat submission, preventing cascading removal of user content. Unused categories can be deleted normally.

Response `409 Conflict`:

```json
{
  "status": 409,
  "data": null,
  "message": null,
  "error": "Cannot delete category while it is used by a public strat or pending submission. Remove those assignments first."
}
```

### Get Category Name

`GET /api/categories/category_name/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "name": "Rush"
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category by id 999 was not found"
}
```

## Operators

Base route: `/api/operators`

### Get All Operators

`GET /api/operators`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Ash",
      "side": "Attack"
    }
  ],
  "message": null,
  "error": null
}
```

### Create Operator

`POST /api/operators`

Request:

```json
{
  "name": "New Operator",
  "side": "Attack"
}
```

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "operatorId": 9
  },
  "message": "Operator added",
  "error": null
}
```

Names are trimmed, required, limited to 100 characters, and case-insensitively unique. Invalid name/side → `400 Bad Request`; duplicate name → `409 Conflict`.

### Update Operator

`PUT /api/operators/{id}`

Uses the same request body and validation as create. Response `200 OK` has message `Operator updated`. A missing operator returns `404 Not Found`; a duplicate name returns `409 Conflict`.

A used operator may be renamed without changing its side. If any row in `strat_operators` or `pending_strat_submission_operators` references it, changing `side` returns `409 Conflict`:

```json
{
  "status": 409,
  "data": null,
  "message": null,
  "error": "Cannot change operator side while it is used by a public strat or pending submission"
}
```

If the operator is unused, changing either name or side is allowed.

### Delete Operator

`DELETE /api/operators/{id}`

Response `200 OK` has message `Operator deleted`; a missing operator returns `404 Not Found`.

Deletion is blocked when the operator is referenced by a public strat or pending strat submission, preventing cascading removal of user content:

```json
{
  "status": 409,
  "data": null,
  "message": null,
  "error": "Cannot delete operator while it is used by a public strat or pending submission. Remove those assignments first."
}
```

Unused operators can be deleted normally.

### Get Operator By ID

`GET /api/operators/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Ash",
    "side": "Attack"
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Operator not found"
}
```

### Get Operator ID By Name

`GET /api/operators/by-name/{name}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Operator not found"
}
```

### Assign Operator To Strat

`POST /api/operators/{operatorId}/assign/{stratId}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Operator assigned successfully",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Could not assign operator to strategy"
}
```

### Remove Operator From Strat

`DELETE /api/operators/{operatorId}/remove/{stratId}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Operator removed from strategy",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Relation not found"
}
```

## Submissions

Base route: `/api/submissions`

These endpoints store user-provided content in pending tables. Approved content is moved into the normal `strats`, `categories`, `strat_categories`, and `strat_operators` tables.

The two public POST endpoints are rate limited per client IP (fixed window, shared across both endpoints): over-limit requests are rejected with `429 Too Many Requests` (empty body). Limits are configured via `RateLimiting:Submissions` (`PermitLimit`, `WindowSeconds`; default 10 requests per 60 seconds).

Both public POST endpoints also have a 512 KiB request-body limit. This accommodates the 256 KiB serialized sketch limit, normal strategy fields and relation IDs, and bounded JSON overhead without allowing deserialization of general-limit-sized public requests. An exactly 512 KiB valid request is accepted; a larger body receives `413 Payload Too Large`. Strategy relation arrays are each limited to 64 entries, including duplicates; validation runs before deduplication and database relation processing.

### Submit Strat For Approval

`POST /api/submissions/strats`

Request:

```json
{
  "name": "Oregon attic execute",
  "videoUrl": "https://youtube.com/watch?v=example",
  "startSec": 12.5,
  "endSec": 27,
  "mapId": 1,
  "bombsiteId": 3,
  "description": "Open attic wall and plant behind half wall.",
  "side": "Attack",
  "categoryIds": [1, 2],
  "operatorIds": [1, 4],
  "sketch": null
}
```

`side`, `name`, and `mapId` are required. Video, timecodes, and content follow the optional rules above. `bombsiteId` is optional; when provided, it must belong to the submitted map. Selected categories and filter operators must match the submitted side. `categoryIds` and `operatorIds` each accept at most 64 entries. `sketch` is an optional typed object validated against the submitted map; see [Sketch schema v1](docs/SKETCH_SCHEMA_V1.md).

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "submissionId": 1
  },
  "message": "Strategy submitted for approval",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Provide a video URL, a sketch, or a non-empty description."
}
```

Missing/invalid side, cross-side filter relations, and invalid sketches also return `400 Bad Request`, for example:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "All selected categories must belong to Attack"
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Map by id 999 does not exist"
}
```

### Submit Category For Approval

`POST /api/submissions/categories`

Request:

```json
{
  "name": "Shield clear",
  "side": "Attack"
}
```

Response `201 Created`:

```json
{
  "status": 201,
  "data": {
    "submissionId": 1
  },
  "message": "Category submitted for approval",
  "error": null
}
```

Response `400 Bad Request`:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Side must be only 'Attack' or 'Defense'"
}
```

## Admin Submission Review

Base route: `/api/submissions/admin`

These endpoints require the `X-Api-Key` header (see [Authentication](#authentication)).

### Get Pending Strat Submissions

`GET /api/submissions/admin/strats`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Oregon attic execute",
      "videoUrl": "https://youtube.com/watch?v=example",
      "startSec": 12.5,
      "endSec": 27,
      "mapId": 1,
      "bombsiteId": 3,
      "description": "Open attic wall and plant behind half wall.",
      "side": "Attack",
      "sketch": null,
      "submittedAt": "2026-06-30T12:00:00",
      "categoryIds": [1, 2],
      "operatorIds": [1, 4]
    }
  ],
  "message": null,
  "error": null
}
```

### Get Pending Strat Submission

`GET /api/submissions/admin/strats/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Oregon attic execute",
    "videoUrl": "https://youtube.com/watch?v=example",
    "startSec": 12.5,
    "endSec": 27,
    "mapId": 1,
    "bombsiteId": 3,
    "description": "Open attic wall and plant behind half wall.",
    "side": "Attack",
    "sketch": null,
    "submittedAt": "2026-06-30T12:00:00",
    "categoryIds": [1, 2],
    "operatorIds": [1, 4]
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strategy submission by ID 999 was not found"
}
```

### Replace or Clear Pending Sketch

`PUT /api/submissions/admin/strats/{id}/sketch`

Uses the same `{ "sketch": { ... } }` and `{ "sketch": null }` body as the published sketch endpoint. The document is validated against the submitted map. Returns `200 OK`, `400 Bad Request` for invalid content, or `404 Not Found` for an unknown pending submission.

### Approve Pending Strat Submission

`POST /api/submissions/admin/strats/{id}/approve`

Approval validates the pending video URL, content invariant, and timecode coupling, then transactionally creates the public strategy and its category/operator relations. It copies `startSec`/`endSec` and the complete typed sketch before removing the pending row. Layout ID, element IDs/types, operator roles, coordinates, scale, rotation, and notes are preserved. Invalid legacy pending content returns `400 Bad Request` and remains pending.

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "stratId": 4
  },
  "message": "Strategy submission approved",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strategy submission by ID 999 was not found"
}
```

### Reject Pending Strat Submission

`DELETE /api/submissions/admin/strats/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Strategy submission rejected",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Strategy submission by ID 999 was not found"
}
```

### Get Pending Category Submissions

`GET /api/submissions/admin/categories`

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Shield clear",
      "side": "Attack",
      "submittedAt": "2026-06-30T12:00:00"
    }
  ],
  "message": null,
  "error": null
}
```

### Get Pending Category Submission

`GET /api/submissions/admin/categories/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "id": 1,
    "name": "Shield clear",
    "side": "Attack",
    "submittedAt": "2026-06-30T12:00:00"
  },
  "message": null,
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category submission by ID 999 was not found"
}
```

### Approve Pending Category Submission

`POST /api/submissions/admin/categories/{id}/approve`

Response `200 OK`:

```json
{
  "status": 200,
  "data": {
    "categoryId": 9
  },
  "message": "Category submission approved",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category submission by ID 999 was not found"
}
```

### Reject Pending Category Submission

`DELETE /api/submissions/admin/categories/{id}`

Response `200 OK`:

```json
{
  "status": 200,
  "data": null,
  "message": "Category submission rejected",
  "error": null
}
```

Response `404 Not Found`:

```json
{
  "status": 404,
  "data": null,
  "message": null,
  "error": "Category submission by ID 999 was not found"
}
```

## Frontend Quick Reference

Read endpoints:

- `GET /api/strats`
- `GET /api/strats/{id}`
- `GET /api/strats/summary`
- `GET /api/strats/category/{id}`
- `GET /api/strats/bymap/{id}`
- `GET /api/strats/byoperator/{id}`
- `GET /api/strats/maps/{id}`
- `GET /api/strats/maps/byname/{mapName}`
- `GET /api/maps`
- `GET /api/maps/{id}`
- `GET /api/reference` (combined maps + bombsites + categories + operators for initial load)
- `GET /api/categories`
- `GET /api/categories/{id}`
- `GET /api/categories/category_name/{id}`
- `GET /api/operators`
- `GET /api/operators/{id}`
- `GET /api/operators/by-name/{name}`
- `GET /api/assets/{id}/content`

Public submission endpoints:

- `POST /api/submissions/strats`
- `POST /api/submissions/categories`

Trusted/admin mutation endpoints:

- `POST /api/strats`
- `PUT /api/strats/{id}`
- `PATCH /api/strats/{id}`
- `PUT /api/strats/{id}/sketch`
- `DELETE /api/strats/{id}`
- `POST /api/strats/assign/strat/{stratId}/category/{categoryId}`
- `DELETE /api/strats/{stratId}/categories/{categoryId}`
- `POST /api/categories`
- `PUT /api/categories/{id}`
- `DELETE /api/categories/{id}`
- `POST /api/operators`
- `PUT /api/operators/{id}`
- `DELETE /api/operators/{id}`
- `POST /api/admin/maps`
- `PUT /api/admin/maps/{id}`
- `DELETE /api/admin/maps/{id}`
- `POST /api/admin/maps/{mapId}/bombsites`
- `PUT /api/admin/maps/{mapId}/bombsites/{id}`
- `DELETE /api/admin/maps/{mapId}/bombsites/{id}`
- `POST /api/admin/maps/{id}/layout`
- `POST /api/admin/operators/{id}/icon`
- `POST /api/admin/operators/{id}/gadget-icon`
- `POST /api/operators/{operatorId}/assign/{stratId}`
- `DELETE /api/operators/{operatorId}/remove/{stratId}`
- `GET /api/submissions/admin/strats`
- `GET /api/submissions/admin/strats/{id}`
- `PUT /api/submissions/admin/strats/{id}/sketch`
- `POST /api/submissions/admin/strats/{id}/approve`
- `DELETE /api/submissions/admin/strats/{id}`
- `GET /api/submissions/admin/categories`
- `GET /api/submissions/admin/categories/{id}`
- `POST /api/submissions/admin/categories/{id}/approve`
- `DELETE /api/submissions/admin/categories/{id}`
