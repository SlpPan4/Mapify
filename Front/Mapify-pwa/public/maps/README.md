# Legacy map layout directory

The constructor does not load images from this directory. Runtime layouts are supplied by `GET /api/reference` through each map's `activeLayout.contentUrl`, and image content is served by the backend's immutable asset endpoint.

To add or replace a layout, use **Maps** in the admin panel and upload a PNG, JPEG, or WebP image. The upload activates a new backend layout version and preserves older assets for existing sketches. A map without an active layout shows an unavailable-layout state and supports sketch-less submission.

These retained files must not be referenced by new PWA components. Backend-managed media is the source of asset metadata and content.
