# `frontend/projects/editor/`

Checks workspace access before showing administration or the in-memory profile and draft editor.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/editor/src/app/app.config.ts) - Registers HTTP, global error listeners and router binding for the resolved page input.
    - [`app.html`](../../../../../../frontend/projects/editor/src/app/app.html) - Presents the draft list, creation form and empty-start confirmation.
    - [`app.routes.ts`](../../../../../../frontend/projects/editor/src/app/app.routes.ts) - Checks management at the app root and editing at `editor`. Only a 204 from the corresponding API check opens that page.
    - [`app.scss`](../../../../../../frontend/projects/editor/src/app/app.scss) - Styles responsive draft cards, profile entry point and creation form.
    - [`app.spec.ts`](../../../../../../frontend/projects/editor/src/app/app.spec.ts) - Checks scope and tab retention during profile edits, draft creation and section changes. Exercises edit isolation and reset, partial profiles, both preview projections and copying an accepted version across profile changes.
    - [`app.ts`](../../../../../../frontend/projects/editor/src/app/app.ts) - Keeps profile and draft snapshots in signals and handles demo navigation.
    - [`workflow.ts`](../../../../../../frontend/projects/editor/src/app/workflow.ts) - Defines sample records, direct profile snapshots, independent forks and the recipient projection.
    - `access/`
      - [`access.html`](../../../../../../frontend/projects/editor/src/app/access/access.html) - Offers sign-in on 401 and sign-out for authenticated sessions. Loads the editor only after approval.
      - [`access.scss`](../../../../../../frontend/projects/editor/src/app/access/access.scss) - Styles the session controls, error message and public resume link.
      - [`access.spec.ts`](../../../../../../frontend/projects/editor/src/app/access/access.spec.ts) - Checks access decisions, sign-in input, antiforgery and failed login privacy.
      - [`access.ts`](../../../../../../frontend/projects/editor/src/app/access/access.ts) - Fetches an antiforgery token and submits login or logout to the account API. Reloads the route on success.
    - `shell/`
      - [`shell.ts`](../../../../../../frontend/projects/editor/src/app/shell/shell.ts) - Hosts the router outlet while the workspace checks access.
    - `workspace/`
      - [`workspace.ts`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.ts) - Applies edits to the selected profile field or draft override.
      - [`workspace.html`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.html) - Shows scope, comparison, heading controls and recipient preview.
      - [`workspace.scss`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.scss) - Keeps scope visible above desktop columns and mobile views.
      - [`workspace.spec.ts`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.spec.ts) - Checks the heading before and after reset in the rendered preview, the save destination and wording preservation.
  - [`index.html`](../../../../../../frontend/projects/editor/src/index.html) - Sets the editor document title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/editor/src/main.ts) - Bootstraps the routing shell with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/editor/src/styles.scss) - Adds editor-only form, focus and button styles to the shared defaults.
- [`tsconfig.app.json`](../../../../../../frontend/projects/editor/tsconfig.app.json) - Includes the editor application's TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/editor/tsconfig.spec.json) - Compiles the editor specs and declaration files with Vitest globals.
