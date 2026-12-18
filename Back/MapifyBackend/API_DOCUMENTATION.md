# Mapify Backend API Documentation

Updated: 2026-12-15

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
- `videoUrl` on every strategy create/update/patch/submission must be an absolute `http` or `https` URL with a host and at most 500 characters. Scheme-less strings, non-URL text, and schemes such as `javascript`, `file`, or `ftp` return `400 Bad Request` before a database write. YouTube, TikTok, Instagram, and direct HTTP(S) video links are accepted.
- Create endpoints return `201 Created` with a `Location` header and the created resource ID in `data`.

## Authentication

Admin routes and all mutating requests are protected by an API key, sent in the `X-Api-Key` header:

- **Protected:** everything under `/api/submissions/admin/...` and `/api/admin/maps/...` (all methods), and all POST/PUT/PATCH/DELETE requests to `/api/strats`, `/api/categories`, `/api/operators`.
- **Public:** all GET requests, `POST /api/submissions/strats` and `POST /api/submissions/categories` (user submissions), and CORS preflight (OPTIONS).
- Missing or wrong key → `401 Unauthorized` with the standard error envelope.
- The key comes from the `AdminApi:Key` configuration value (usually supplied as the `AdminApi__Key` environment variable). In Development it defaults to the public dev key `mapify-dev-admin-key` (see `appsettings.Development.json`). Outside Development the app refuses to start unless a unique key is provided.

- Public frontend submission endpoints should use `/api/submissions/...`, not the direct `/api/strats` or `/api/categories` create endpoints.
- When submitting a strategy, all selected `categoryIds` must belong to the same `side`, all selected `operatorIds` must belong to the same `side`, and the two sides must match if both lists are provided.

## Data Shapes

### Strat

```json
{
  "id": 1,
  "name": "Cool Ash Rush",
  "videoUrl": "https://www.youtube.com/watch?v=example",
  "mapId": 7,
  "description": "",
  "bombsiteId": 31
}
```

`bombsiteId` is `null` when the strat is not tagged with a bombsite.

### Strat Detail

Returned by `GET /api/strats/{id}`. Includes the related map, bombsite, categories, and operators.

```json
{
  "id": 1,
  "name": "Cool Ash Rush",
  "videoUrl": "https://www.youtube.com/watch?v=example",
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
  "side": "Attack"
}
```

### Strat Submission

```json
{
  "id": 1,
  "name": "Oregon attic execute",
  "videoUrl": "https://youtube.com/watch?v=example",
  "mapId": 1,
  "bombsiteId": 3,
  "description": "Open attic wall and plant behind half wall.",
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

Returns all strategies enriched with their map, bombsite, derived side, categories, and operators. Useful for list views in the admin panel.

Response `200 OK`:

```json
{
  "status": 200,
  "data": [
    {
      "id": 1,
      "name": "Cool Ash Rush",
      "videoUrl": "https://www.youtube.com/watch?v=example",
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
  "mapName": "Oregon",
  "description": "Push through attic and plant behind half wall.",
  "bombsiteId": 1
}
```

All fields except `description` and `bombsiteId` are required. `bombsiteId` is optional; when provided, the bombsite must exist and belong to the strat's map.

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

Fully replaces an existing strategy. All fields are required.

Request:

```json
{
  "name": "Oregon rush",
  "videoUrl": "https://youtube.com/watch?v=example",
  "mapName": "Oregon",
  "description": "Updated description",
  "bombsiteId": 1
}
```

`bombsiteId` may be `null` to clear the bombsite; when set, the bombsite must belong to the strat's map.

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

Partially updates an existing strategy. Only provided fields are changed. If `mapName` changes the map and `bombsiteId` is omitted, the previous bombsite is cleared; patching the same map preserves it. A provided `bombsiteId` must belong to the resulting map.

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
        ]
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

### Submit Strat For Approval

`POST /api/submissions/strats`

Request:

```json
{
  "name": "Oregon attic execute",
  "videoUrl": "https://youtube.com/watch?v=example",
  "mapId": 1,
  "bombsiteId": 3,
  "description": "Open attic wall and plant behind half wall.",
  "categoryIds": [1, 2],
  "operatorIds": [1, 4]
}
```

`bombsiteId` is optional; when provided, the bombsite must exist and belong to the submitted map.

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
  "error": "VideoUrl is required"
}
```

Returned when selected categories or operators have mismatched sides:

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "All selected categories must belong to the same side"
}
```

```json
{
  "status": 400,
  "data": null,
  "message": null,
  "error": "Selected operators belong to Attack, but selected categories belong to Defense"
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
      "mapId": 1,
      "bombsiteId": 3,
      "description": "Open attic wall and plant behind half wall.",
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
    "mapId": 1,
    "bombsiteId": 3,
    "description": "Open attic wall and plant behind half wall.",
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

### Approve Pending Strat Submission

`POST /api/submissions/admin/strats/{id}/approve`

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

Public submission endpoints:

- `POST /api/submissions/strats`
- `POST /api/submissions/categories`

Trusted/admin mutation endpoints:

- `POST /api/strats`
- `PUT /api/strats/{id}`
- `PATCH /api/strats/{id}`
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
- `POST /api/operators/{operatorId}/assign/{stratId}`
- `DELETE /api/operators/{operatorId}/remove/{stratId}`
- `GET /api/submissions/admin/strats`
- `GET /api/submissions/admin/strats/{id}`
- `POST /api/submissions/admin/strats/{id}/approve`
- `DELETE /api/submissions/admin/strats/{id}`
- `GET /api/submissions/admin/categories`
- `GET /api/submissions/admin/categories/{id}`
- `POST /api/submissions/admin/categories/{id}/approve`
- `DELETE /api/submissions/admin/categories/{id}`
