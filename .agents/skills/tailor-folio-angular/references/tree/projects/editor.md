# `frontend/projects/editor/`

Demonstrates in-memory profile editing and independent job-specific drafts.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/editor/src/app/app.config.ts) — Registers the Angular router, global browser error listeners and HTTP client for owner services.
    - [`app.html`](../../../../../../frontend/projects/editor/src/app/app.html) — Presents the draft list, creation form and empty-start confirmation.
    - [`app.routes.ts`](../../../../../../frontend/projects/editor/src/app/app.routes.ts) — Defines the editor’s currently empty route list. The public demo switches views in memory.
    - [`app.scss`](../../../../../../frontend/projects/editor/src/app/app.scss) — Styles responsive draft cards, profile entry point and creation form.
    - [`app.spec.ts`](../../../../../../frontend/projects/editor/src/app/app.spec.ts) — Exercises isolation, comparison, reset, partial profiles and recipient data filtering.
    - [`app.ts`](../../../../../../frontend/projects/editor/src/app/app.ts) — Keeps profile and draft snapshots in signals and handles demo navigation.
    - [`workflow.ts`](../../../../../../frontend/projects/editor/src/app/workflow.ts) — Defines sample records, direct profile snapshots, independent forks and the recipient projection.
    - `workspace/`
      - [`workspace.ts`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.ts) — Applies edits to the selected profile field or draft override.
      - [`workspace.html`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.html) — Shows scope, comparison, heading controls and recipient preview.
      - [`workspace.scss`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.scss) — Keeps scope visible above desktop columns and mobile views.
      - [`workspace.spec.ts`](../../../../../../frontend/projects/editor/src/app/workspace/workspace.spec.ts) — Checks heading reset, save destination and wording preservation.
  - [`index.html`](../../../../../../frontend/projects/editor/src/index.html) — Sets the editor document title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/editor/src/main.ts) — Bootstraps the editor root with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/editor/src/styles.scss) — Adds editor-only form, focus and button styles to the shared defaults.
- [`tsconfig.app.json`](../../../../../../frontend/projects/editor/tsconfig.app.json) — Includes the editor application’s TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/editor/tsconfig.spec.json) — Compiles the editor specs and declaration files with Vitest globals.
