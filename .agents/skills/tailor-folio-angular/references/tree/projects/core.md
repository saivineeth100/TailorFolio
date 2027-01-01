# `frontend/projects/core/`

Validates account, session, role, print setting and owner catalog responses.

- [`package.json`](../../../../../../frontend/projects/core/package.json) - Declares the `core` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - [`account.ts`](../../../../../../frontend/projects/core/src/lib/account.ts) - Reads the deployment measurement policy for the sharing form. Resolves site rights and per-resume overrides, sends role updates and rechecks workspace membership, lists revisions, sends rename and delete requests with the expected name and manages members and restored copies. Allows 90 seconds for PDF staging and 20 seconds for ordinary protected requests. Rechecks the route and session on tab return without canceling pending writes for the same account. Checks roles and identity, loads private resources and sends antiforgery-protected commands, including sample resume creation and tailoring requests. Supports private revision renames, homepage status and publication requests. Validates share cursors and delivery IDs. Reads authenticated revision engagement reports with scoped filters. Reads owner delivery settings and sends antiforgery-protected measurement and link disablement commands.
    - [`account.spec.ts`](../../../../../../frontend/projects/core/src/lib/account.spec.ts) - Checks delegated audit access, override revocation, workspace selection, role loss and malformed version lists. Tests PDF staging timeouts, ordinary timeouts, cancellation on session expiry, malformed tokens, profile ownership and receipt mismatches, expiry and cancellation of account reads. Checks rename request paths and antiforgery headers as well as revision and cursor parameters.
    - [`catalog.spec.ts`](../../../../../../frontend/projects/core/src/lib/catalog.spec.ts) - Intercepts the HTTP request, checks the query string and verifies that extra fields are stripped. Accepts empty lists and rejects invalid versions, malformed responses and mixed valid and invalid items.
    - [`catalog.ts`](../../../../../../frontend/projects/core/src/lib/catalog.ts) - Requests `GET /v1/designs?kind=component`. Validates built-in and custom IDs, versions and origins, returning only those fields.
  - [`public-api.ts`](../../../../../../frontend/projects/core/src/public-api.ts) - Exports account and catalog services and types through the public `core` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/core/tsconfig.lib.json) - Enables declaration output for `core` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/core/tsconfig.spec.json) - Includes `core` test sources and Vitest globals in a separate compilation.
