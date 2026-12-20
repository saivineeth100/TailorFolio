<!-- skill file map -->
# `frontend/projects/design-studio/`

Owns the editable section heading field and previews it using the shared renderer.

- [`package.json`](../../../../../../frontend/projects/design-studio/package.json) — Declares the `design-studio` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - `preview/`
      - [`preview.html`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.html) — Connects the labeled text field to the change event and passes the current title into `tf-heading`.
      - [`preview.scss`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.scss) — Styles the input, keyboard focus outline and preview panel. Uses `--resume-ink` for its border.
      - [`preview.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.spec.ts) — Checks the accessible label and verifies that editing emits the new value while leaving the supplied title unchanged.
      - [`preview.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.ts) — Defines `tf-preview` with a required title, a `titleChange` output and the imported `Heading` renderer.
  - [`public-api.ts`](../../../../../../frontend/projects/design-studio/src/public-api.ts) — Exports the `Preview` component through the public `design-studio` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/design-studio/tsconfig.lib.json) — Enables declaration output for `design-studio` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/design-studio/tsconfig.spec.json) — Includes `design-studio` test sources and Vitest globals in a separate compilation.
