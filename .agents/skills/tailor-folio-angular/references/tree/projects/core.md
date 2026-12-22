# `frontend/projects/core/`

Reads the owner catalog and validates incoming JSON before exposing component metadata.

- [`package.json`](../../../../../../frontend/projects/core/package.json) - Declares the `core` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - [`catalog.spec.ts`](../../../../../../frontend/projects/core/src/lib/catalog.spec.ts) - Intercepts the HTTP request, checks the query string and verifies that extra fields are stripped. Accepts empty lists and rejects invalid versions, malformed responses and mixed valid and invalid items.
    - [`catalog.ts`](../../../../../../frontend/projects/core/src/lib/catalog.ts) - Requests `GET /v1/designs?kind=component`. Validates each built-in ID, version and origin, returning only those public fields.
  - [`public-api.ts`](../../../../../../frontend/projects/core/src/public-api.ts) - Exports `Catalog` and `ComponentVersion` through the public `core` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/core/tsconfig.lib.json) - Enables declaration output for `core` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/core/tsconfig.spec.json) - Includes `core` test sources and Vitest globals in a separate compilation.
