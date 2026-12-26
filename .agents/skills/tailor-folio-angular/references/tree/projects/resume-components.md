# `frontend/projects/resume-components/`

Renders semantic pages from permitted text in both applications.

- [`package.json`](../../../../../../frontend/projects/resume-components/package.json) - Declares the `resume-components` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - `catalog/catalog-block/`
      - [`catalog-block.ts`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.ts) - Declares the shared resolved block inputs and derives safe web destinations and visible list items.
      - [`catalog-block.html`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.html) - Dispatches exact version 1 blocks to trusted markup and collapses empty values.
      - [`catalog-block.scss`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.scss) - Defines shared body text and decorative spacing.
      - [`catalog-block.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.spec.ts) - Checks semantic markup, escaped values, partial dates, link validation and empty or unsupported blocks.
    - `resume-page/`
      - [`resume-page.ts`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.ts) - Defines the read-only presentation model and required page input.
      - [`resume-page.html`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.html) - Renders contact details and dispatches populated section headings and text through the shared catalog renderer.
      - [`resume-page.scss`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.scss) - Scopes typography, wrapping and print breaks.
      - [`resume-page.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.spec.ts) - Verifies escaping, order and empty-section omission.
    - `primitives/`
      - `heading/`
        - [`heading.html`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.html) - Interpolates the supplied text into an `h2`, keeping markup in the title literal.
        - [`heading.scss`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.scss) - Sets the heading's serif type, line height, `--resume-ink` fallback and wrapping for long unbroken words.
        - [`heading.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.spec.ts) - Passes markup-like text and verifies that the `h2` contains the original text and no injected elements.
        - [`heading.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.ts) - Defines `tf-heading` with a required string input. It has no session, HTTP or editor dependency.
  - [`public-api.ts`](../../../../../../frontend/projects/resume-components/src/public-api.ts) - Exports `CatalogBlock`, `ResolvedCatalogBlock`, `Heading`, `ResumePage` and `ResumeContent` through the public `resume-components` import.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/resume-components/tsconfig.lib.json) - Enables declaration output for `resume-components` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/resume-components/tsconfig.spec.json) - Includes `resume-components` test sources and Vitest globals in a separate compilation.
