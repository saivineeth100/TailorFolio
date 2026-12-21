# `frontend/projects/editor/`

Owns the live title, reset behavior and editor-only preview theme.

- `src/`
  - `app/`
    - [`app.config.ts`](../../../../../../frontend/projects/editor/src/app/app.config.ts) - Registers the Angular router, global browser error listeners and HTTP client for owner services.
    - [`app.html`](../../../../../../frontend/projects/editor/src/app/app.html) - Labels the resume heading preview, binds it to the title signal and disables the reset button when the sample is already at its initial value.
    - [`app.routes.ts`](../../../../../../frontend/projects/editor/src/app/app.routes.ts) - Defines the editor's currently empty route list. The heading sample renders in the root component.
    - [`app.scss`](../../../../../../frontend/projects/editor/src/app/app.scss) - Scopes the blue `--resume-ink` override to the preview and separates the reset control from it.
    - [`app.spec.ts`](../../../../../../frontend/projects/editor/src/app/app.spec.ts) - Enters a new title, verifies the rendered `h2` and resets the field and heading through the shared button.
    - [`app.ts`](../../../../../../frontend/projects/editor/src/app/app.ts) - Initializes the local `Experience` title signal and imports `Preview` and `Action`. Reloading drops the edit.
  - [`index.html`](../../../../../../frontend/projects/editor/src/index.html) - Sets the editor document title, viewport, base URL and favicon, and provides the `app-root` mount point.
  - [`main.ts`](../../../../../../frontend/projects/editor/src/main.ts) - Bootstraps the editor root with its Angular providers and reports startup errors to the console.
  - [`styles.scss`](../../../../../../frontend/projects/editor/src/styles.scss) - Imports the workspace stylesheet into the editor build so shared layout and print rules apply.
- [`tsconfig.app.json`](../../../../../../frontend/projects/editor/tsconfig.app.json) - Includes the editor application's TypeScript sources and excludes specs and test globals.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/editor/tsconfig.spec.json) - Compiles the editor specs and declaration files with Vitest globals.
