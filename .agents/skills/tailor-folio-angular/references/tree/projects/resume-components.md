<!-- skill file map -->
# `frontend/projects/resume-components/`

Renders the same semantic heading in the editor preview and the recipient sample.

- [`package.json`](../../../../../../frontend/projects/resume-components/package.json) — Declares the `resume-components` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - `primitives/`
      - `heading/`
        - [`heading.html`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.html) — Interpolates the supplied text into an `h2`, keeping markup in the title literal.
        - [`heading.scss`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.scss) — Sets the heading’s serif type, line height, `--resume-ink` fallback and wrapping for long unbroken words.
        - [`heading.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.spec.ts) — Passes markup-like text and verifies that the `h2` contains the original text and no injected elements.
        - [`heading.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.ts) — Defines `tf-heading` with a required string input. It has no session, HTTP or editor dependency.
  - [`public-api.ts`](../../../../../../frontend/projects/resume-components/src/public-api.ts) — Exports the `Heading` component through the public `resume-components` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/resume-components/tsconfig.lib.json) — Enables declaration output for `resume-components` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/resume-components/tsconfig.spec.json) — Includes `resume-components` test sources and Vitest globals in a separate compilation.
