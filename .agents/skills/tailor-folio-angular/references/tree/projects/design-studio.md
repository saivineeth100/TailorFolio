# `frontend/projects/design-studio/`

Authors draft layouts, themes and custom components and presents shared previews.

- [`package.json`](../../../../../../frontend/projects/design-studio/package.json) - Declares the `design-studio` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - [`design.ts`](../../../../../../frontend/projects/design-studio/src/lib/design.ts) - Types designs, library samples and private layout trials, explains resolver diagnostics, walks layout nodes and applies ordered changes.
    - `studio/`
      - [`studio.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.ts) - Coordinates tool navigation, starter comparisons, trial edits, sibling drag ordering and field selection from the canvas.
      - [`section-placement.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.ts) - Moves sections between named layout regions while retaining their identities and controls order within each region.
      - [`section-placement.html`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.html) - Offers a destination picker for each section, including omitted items.
      - [`section-placement.scss`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.scss) - Fits the placement controls to the panel width and highlights omitted content.
      - [`studio.html`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.html) - Shows catalog-supplied style choices and inheritance, a collapsible layout gallery, field actions, a style inspector and measured private layout trials.
      - [`studio.scss`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.scss) - Places selected properties to the right of the desktop preview, constrains gallery thumbnails and switches between tools and live view on phones. Places the layout controls next to the preview on desktop and above it on phones.
      - [`studio.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.spec.ts) - Checks that placing an unplaced node retains its placement ID.
    - `component-authoring/`
      - [`component-authoring.ts`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.ts) - Edits named recipes and allowed field bindings and builds synthetic previews.
      - [`component-authoring.html`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.html) - Shows the builder, version comparisons and archive controls.
      - [`component-authoring.scss`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.scss) - Stacks the library entries and recipe controls.
      - [`component-authoring.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.spec.ts) - Verifies that save emits field selectors and keeps synthetic preview text out of the recipe.
    - `style-fields/`
      - [`style-fields.ts`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.ts) - Edits bounded typed theme or page declarations and removes one override at a time.
      - Pairs the color picker with a hex input, distinguishes inherited values and offers local resets.
      - [`style-fields.scss`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.scss) - Fits tokens into a responsive control grid.
      - Tests initial saved font selection and resetting a local token.
    - `preview/`
      - [`preview.html`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.html) - Connects the labeled text field to the change event and passes the current title into `tf-heading`.
      - [`preview.scss`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.scss) - Styles the input, keyboard focus outline and preview panel. Uses `--resume-ink` for its border.
      - [`preview.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.spec.ts) - Checks the accessible label and verifies that editing emits the new value while leaving the supplied title unchanged.
      - [`preview.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.ts) - Defines `tf-preview` with a required title, a `titleChange` output and the imported `Heading` renderer.
  - [`public-api.ts`](../../../../../../frontend/projects/design-studio/src/public-api.ts) - Exports the studio, design types and sample heading preview.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/design-studio/tsconfig.lib.json) - Enables declaration output for `design-studio` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/design-studio/tsconfig.spec.json) - Includes `design-studio` test sources and Vitest globals in a separate compilation.
