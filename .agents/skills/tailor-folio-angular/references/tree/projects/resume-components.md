# `frontend/projects/resume-components/`

Renders semantic pages from permitted text in both applications.

- [`package.json`](../../../../../../frontend/projects/resume-components/package.json) - Declares the `resume-components` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - [`sample-resume.ts`](../../../../../../frontend/projects/resume-components/src/lib/sample-resume.ts) - Supplies only the public career records shared by the recipient page and sample workspace.
    - [`catalog/block-values.ts`](../../../../../../frontend/projects/resume-components/src/lib/catalog/block-values.ts) - Validates partial ISO dates and normalizes safe web destinations for shared renderers and profile validation.
    - `catalog/catalog-block/`
      - [`catalog-block.ts`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.ts) - Declares the shared resolved block inputs and derives safe web destinations and visible list items.
      - [`catalog-block.html`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.html) - Dispatches exact version 1 blocks to trusted markup and collapses empty values.
      - [`catalog-block.scss`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.scss) - Defines shared body text and decorative spacing.
      - [`catalog-block.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/catalog/catalog-block/catalog-block.spec.ts) - Checks semantic markup, escaped values, partial dates, link validation and empty or unsupported blocks.
    - `records/`
      - [`record-definitions.ts`](../../../../../../frontend/projects/resume-components/src/lib/records/record-definitions.ts) - Defines the record families, grouping names, field roles and required titles.
      - [`present-record.ts`](../../../../../../frontend/projects/resume-components/src/lib/records/present-record.ts) - Builds a render plan from resolved fields, checks exact versions and variants, and omits empty metadata, lists and links.
      - `record-block/`
        - [`record-block.ts`](../../../../../../frontend/projects/resume-components/src/lib/records/record-block/record-block.ts) - Accepts a read-only render plan and reuses the shared catalog blocks.
        - [`record-block.html`](../../../../../../frontend/projects/resume-components/src/lib/records/record-block/record-block.html) - Renders a record heading, surviving details and body fields in semantic order.
        - [`record-block.scss`](../../../../../../frontend/projects/resume-components/src/lib/records/record-block/record-block.scss) - Stacks details in standard mode and wraps them in compact mode.
        - [`record-block.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/records/record-block/record-block.spec.ts) - Exercises both variants for every family, empty and restricted fields, partial dates, safe links and long text.
    - `resume-page/`
      - [`resume-page.ts`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.ts) - Defines the read-only page model and discards record sections with no visible content.
      - [`resume-page.html`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.html) - Composes original text and populated record sections with the same shared catalog renderer.
      - [`resume-page.scss`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.scss) - Scopes typography, wrapping and print breaks.
      - [`resume-page.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/resume-page/resume-page.spec.ts) - Verifies escaping, order and empty-section omission.
    - `primitives/`
      - `heading/`
        - [`heading.html`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.html) - Interpolates the supplied text into an `h2`, keeping markup in the title literal.
        - [`heading.scss`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.scss) - Sets the heading's serif type, line height, `--resume-ink` fallback and wrapping for long unbroken words.
        - [`heading.spec.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.spec.ts) - Passes markup-like text and verifies that the `h2` contains the original text and no injected elements.
        - [`heading.ts`](../../../../../../frontend/projects/resume-components/src/lib/primitives/heading/heading.ts) - Defines `tf-heading` with a required string input. It has no session, HTTP or editor dependency.
  - [`public-api.ts`](../../../../../../frontend/projects/resume-components/src/public-api.ts) - Exports the public sample, shared page, record presentation, catalog and date validation contracts.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/resume-components/tsconfig.lib.json) - Enables declaration output for `resume-components` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/resume-components/tsconfig.spec.json) - Includes `resume-components` test sources and Vitest globals in a separate compilation.
