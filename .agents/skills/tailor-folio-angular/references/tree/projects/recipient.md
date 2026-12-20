<!-- skill file map -->
# `frontend/projects/recipient/`

Displays the independent read-only résumé sample and adapts the page for printing.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/recipient/src/app/app.config.ts) — Registers routing and browser error listeners without the owner HTTP client or session services.
    - [`app.html`](../../../../../../frontend/projects/recipient/src/app/app.html) — Composes the sample résumé using the shared `tf-heading` and static recipient content.
    - [`app.routes.ts`](../../../../../../frontend/projects/recipient/src/app/app.routes.ts) — Defines the recipient’s currently empty route list. The sample renders directly in the root component.
    - [`app.scss`](../../../../../../frontend/projects/recipient/src/app/app.scss) — Separates the résumé heading with a rule and hides the application header when printing.
    - [`app.spec.ts`](../../../../../../frontend/projects/recipient/src/app/app.spec.ts) — Asserts that the shared heading displays `Experience` and the page contains no owner inputs or buttons.
    - [`app.ts`](../../../../../../frontend/projects/recipient/src/app/app.ts) — Imports only the shared `Heading` component into the recipient root. It holds no editing state.
  - [`index.html`](../../../../../../frontend/projects/recipient/src/index.html) — Sets the recipient document title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/recipient/src/main.ts) — Bootstraps the recipient root with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/recipient/src/styles.scss) — Imports the workspace stylesheet into the recipient build so shared layout and print rules apply.
- [`tsconfig.app.json`](../../../../../../frontend/projects/recipient/tsconfig.app.json) — Includes the recipient application’s TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/recipient/tsconfig.spec.json) — Compiles the recipient specs and declaration files with Vitest globals.
