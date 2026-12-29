# `frontend/projects/recipient/`

Displays the public resume at the site root and adapts the page for printing.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/recipient/src/app/app.config.ts) - Registers routing and browser error listeners with a public HTTP client.
    - [`app.html`](../../../../../../frontend/projects/recipient/src/app/app.html) - Renders the published bundle through the shared document preview and shows loading and availability states.
    - [`app.routes.ts`](../../../../../../frontend/projects/recipient/src/app/app.routes.ts) - Routes the homepage and lazily loads the shared web and PDF pages.
    - [`app.scss`](../../../../../../frontend/projects/recipient/src/app/app.scss) - Frames the public resume at a responsive reading width and removes the masthead and shadow in print.
    - [`app.spec.ts`](../../../../../../frontend/projects/recipient/src/app/app.spec.ts) - Checks recipient-only rendering, invalid bundles and withdrawal.
    - [`app.ts`](../../../../../../frontend/projects/recipient/src/app/app.ts) - Loads the versioned homepage publication through the anonymous endpoint and validates its document with the shared parser.
    - [`hosted-reference.ts`](../../../../../../frontend/projects/recipient/src/app/hosted-reference.ts) - Validates the opaque reference and builds the share API path.
    - `hosted-share/`
      - [`hosted-share.ts`](../../../../../../frontend/projects/recipient/src/app/hosted-share/hosted-share.ts) - Loads the approved document and rechecks access on return to the tab.
      - [`hosted-share.html`](../../../../../../frontend/projects/recipient/src/app/hosted-share/hosted-share.html) and [`hosted-share.scss`](../../../../../../frontend/projects/recipient/src/app/hosted-share/hosted-share.scss) - Present the shared document and unavailable states.
      - [`hosted-share.spec.ts`](../../../../../../frontend/projects/recipient/src/app/hosted-share/hosted-share.spec.ts) - Checks rendering and withdrawal.
    - `hosted-pdf/`
      - [`hosted-pdf.ts`](../../../../../../frontend/projects/recipient/src/app/hosted-pdf/hosted-pdf.ts) - Rechecks access on navigation and renders the approved pages using the bundled PDF worker.
      - [`hosted-pdf.html`](../../../../../../frontend/projects/recipient/src/app/hosted-pdf/hosted-pdf.html) and [`hosted-pdf.scss`](../../../../../../frontend/projects/recipient/src/app/hosted-pdf/hosted-pdf.scss) - Group page controls and permitted downloads in one toolbar, with accessible text and a responsive page link list.
      - [`hosted-pdf.spec.ts`](../../../../../../frontend/projects/recipient/src/app/hosted-pdf/hosted-pdf.spec.ts) - Checks that denied access stops PDF loading.
    - `recipient-shell/`
      - [`recipient-shell.ts`](../../../../../../frontend/projects/recipient/src/app/recipient-shell/recipient-shell.ts) and [`recipient-shell.spec.ts`](../../../../../../frontend/projects/recipient/src/app/recipient-shell/recipient-shell.spec.ts) - Provide and check the public router outlet.
  - [`index.html`](../../../../../../frontend/projects/recipient/src/index.html) - Sets the public page title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/recipient/src/main.ts) - Bootstraps the recipient routing shell with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/recipient/src/styles.scss) - Owns the public reading width and header layout and sets the type size for the printed resume.
- [`tsconfig.app.json`](../../../../../../frontend/projects/recipient/tsconfig.app.json) - Includes the recipient application's TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/recipient/tsconfig.spec.json) - Compiles the recipient specs and declaration files with Vitest globals.
