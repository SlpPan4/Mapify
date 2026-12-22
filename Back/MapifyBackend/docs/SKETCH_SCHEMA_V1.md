# Strategy sketch schema version 1

A sketch is a typed JSON document associated with a strategy or pending strategy submission. The API accepts and returns an object. Dapper serializes the object to JSON TEXT only at the SQLite boundary; base64 images and JSON strings nested inside JSON strings are not accepted.

## Document

```json
{
  "schemaVersion": 1,
  "layoutId": 1,
  "canvas": {
    "width": 1280,
    "height": 840
  },
  "elements": [
    {
      "id": "01JOPERATOR0001",
      "type": "operator",
      "operatorId": 1,
      "assetId": 31,
      "role": "friendly",
      "x": 840,
      "y": 650,
      "scale": 1,
      "rotation": 0
    },
    {
      "id": "01JNOTE00000001",
      "type": "note",
      "x": 1120,
      "y": 430,
      "text": "Rush through balcony"
    }
  ]
}
```

The example IDs are illustrative; any unique non-empty IDs within the documented limit are valid. Element `type` may appear before or after `id`. `role` values use lower camel case in JSON: `friendly`, `enemy`, or `neutral`.

`layoutId` must identify an existing layout belonging to the strategy's map. It may reference an inactive layout, which keeps old sketches usable after a new layout becomes active. `canvas` must exactly match that layout's stored dimensions.

Coordinates are positions in layout pixels, with `(0, 0)` at the top-left. They are not browser/screen pixels or percentages. X and Y are finite numbers within the inclusive canvas bounds. Clients scale between screen and layout coordinates themselves.

## Elements

Schema 1 supports only these discriminators:

- `operator`: existing `operatorId`, required point coordinates, optional nullable `assetId`, and optional `role`, `scale`, and `rotation`. When present, `assetId` must identify media whose kind is `operator_icon`; `null` or an omitted value represents an initials-only placeholder. Scale defaults to 1 and rotation defaults to 0 when omitted.
- `note`: required point coordinates and non-empty plain-text `text`. JSON carries text, not HTML or rendered content. Newlines, carriage returns, and tabs are allowed; other control characters are rejected.

Sketch operators can belong to either game side. They are visual elements, not strategy filter relations, and are never merged into `operatorIds`. The operator's current icon reference does not have to equal a non-null sketch asset: old sketches retain their original immutable icon after an operator icon replacement. Placeholders retain the operator ID, role, position, scale, and rotation without referencing media.

The polymorphic contract can add future discriminators in a later schema, but `arrow`, `gadget`, `visionCone`, and all other types are rejected now. Unknown schema versions are also rejected.

## Limits and numeric validation

| Constraint | Schema 1 limit |
| --- | --- |
| Serialized document | 262,144 UTF-8 bytes (256 KiB) |
| Elements | 0–200 |
| Element ID | Non-empty, unique within the document, at most 64 characters |
| Note | 1–500 characters; whitespace-only notes are invalid |
| Scale | Finite, 0.1–10 inclusive |
| Rotation | Finite, -360–360 degrees inclusive |
| Coordinates | Finite, within the referenced layout canvas |
| Canvas | Positive integer dimensions exactly equal to the layout |

Non-finite numbers are invalid. Invalid references, duplicate IDs, malformed JSON, unsupported discriminators, oversized values, and canvas mismatches return `400 Bad Request` without saving the document. The API's JSON parser also enforces its normal nesting and syntax constraints.

## Persistence and approval flow

1. A public client sends `sketch` in `POST /api/submissions/strats`, together with required `side`, map, and filter relations.
2. The backend validates the sketch against the submitted map and stores it in `pending_strat_submissions.sketch_json`.
3. `GET /api/submissions/admin/strats/{id}` returns the typed pending sketch for moderation.
4. Approval copies the document to `strats.sketch_json` with its layout, element IDs, roles, coordinates, scale, rotation, and notes intact.
5. `GET /api/strats/{id}` returns the typed public sketch.

Old records with no sketch return `"sketch": null`. Sketch operators do not affect the side checks applied to selected categories and filter operators.

## Moderator editing

These admin-protected endpoints replace or clear a sketch:

```text
PUT /api/submissions/admin/strats/{id}/sketch
PUT /api/strats/{id}/sketch
```

Replace body:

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

Clear body:

```json
{
  "sketch": null
}
```

The document is validated against the current strategy map before replacement. Admin create and full-update DTOs also accept `sketch`; full update replaces or clears it. A non-null `sketch` in a patch replaces it, while an omitted or null patch value leaves it unchanged; use the dedicated endpoint to clear explicitly.

The backend does not compose images, render sketches, export PNG/SVG, or render Discord/Telegram output. Those clients consume the JSON document and asset URLs instead.
