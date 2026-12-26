# `frontend/projects/recipient/`

Displays the public resume at the site root and adapts the page for printing.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/recipient/src/app/app.config.ts) - Registers routing and browser error listeners without the owner HTTP client or session services.
    - [`app.html`](../../../../../../frontend/projects/recipient/src/app/app.html) - Composes the sample resume using the shared `tf-resume-page`.
    - [`app.routes.ts`](../../../../../../frontend/projects/recipient/src/app/app.routes.ts) - Defines the recipient's currently empty route list. The sample renders directly in the root component.
    - [`app.scss`](../../../../../../frontend/projects/recipient/src/app/app.scss) - Sets the reading width and uses the full printable width without the site header.
    - [`app.spec.ts`](../../../../../../frontend/projects/recipient/src/app/app.spec.ts) - Checks the public identity, work, training and project link and the absence of personal contact fields and editing controls.
    - [`app.ts`](../../../../../../frontend/projects/recipient/src/app/app.ts) - Displays the same curated public profile that seeds the sample workspace.
  - [`index.html`](../../../../../../frontend/projects/recipient/src/index.html) - Sets the sample resume title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/recipient/src/main.ts) - Bootstraps the recipient root with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/recipient/src/styles.scss) - Imports shared layout styles and sets the type size for the printed resume.
- [`tsconfig.app.json`](../../../../../../frontend/projects/recipient/tsconfig.app.json) - Includes the recipient application's TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/recipient/tsconfig.spec.json) - Compiles the recipient specs and declaration files with Vitest globals.
