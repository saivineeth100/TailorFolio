# `frontend/projects/design-studio/`

Authors draft layouts, themes and custom components and presents shared previews.

- [`package.json`](../../../../../../frontend/projects/design-studio/package.json) - Declares the `design-studio` package, Angular peer dependencies and public entry point for library consumers.
- `src/`
  - `lib/`
    - [`design.ts`](../../../../../../frontend/projects/design-studio/src/lib/design.ts) - Types wording fields and edits, designs, library samples and layout changes, explains resolver diagnostics, walks layout nodes and applies ordered changes.
    - `studio/`
      - [`studio.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.ts) - Selects a layout on the current canvas. Connects the current record to the builder and offers compatible saved versions for application. Checks component drop compatibility and tracks collapsed branches, breadcrumbs, zoom and inline edits. Coordinates direct text previews, layout, theme and selection settings with the structure panel and maps preview handles to the section controls.
      - [`section-placement.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.ts) - Validates section drops, preserves placement identity and applies order or column changes in a single design update.
      - [`section-placement.html`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.html) - Names the hovered section and shares placement and reorder controls between the preview hover toolbar, section options and in-place layout editing.
      - [`section-placement.scss`](../../../../../../frontend/projects/design-studio/src/lib/studio/section-placement.scss) - Fits section names to the hover menu. Shows section drop indicators, empty targets and a floating toolbar on hover or keyboard focus.
      - [`studio.html`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.html) - Opens the builder from a selected record or the searchable component library. Hosts in-place layout selection, the design toolbar, component targets, inline canvas editor and print preview. Shows Content, Style and Component tabs with inline wording fields. Places the section navigator and searchable tree beside the preview and supplies interactive section tools to the renderer.
      - [`studio.scss`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.scss) - Shows print preview in mobile live view. Expands component authoring across the studio. Fits the zoom controls and collapsible panes. Sizes the inspector fields and positions settings on the left and structure on the right with separate scroll areas. Switches views on phones.
      - [`studio.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/studio/studio.spec.ts) - Checks field order, protected values, edit targets, placement identity, block selection and version-specific style inheritance.
    - `component-authoring/`
      - [`component-authoring.ts`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.ts) - Manages block history, ordering, slot bindings and scrolling the selection into view. Projects sample or private record values into the isolated canvas and a local resume preview. Emits only the recipe for saving.
      - [`component-authoring.html`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.html) - Presents the component toolbar, preview settings, searchable elements, field choices, live preview, structure and library version controls.
      - [`component-authoring.scss`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.scss) - Keeps the back label on one line and lays out the toolbar, independent panels, zoomable canvas and mobile inspector tabs.
      - [`component-authoring.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/component-authoring/component-authoring.spec.ts) - Checks tile search, creation and temporary sample wording. Verifies that save emits field selectors and keeps synthetic preview text out of the recipe.
    - `style-fields/`
      - [`style-fields.ts`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.ts) - Groups typed style controls, combines theme colors with swatches and optionally links page margins.
      - [`style-fields.html`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.html) - Offers font and weight samples, sliders and linked margins. Pairs the color picker with a hex input, distinguishes inherited values and offers local resets.
      - [`style-fields.scss`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.scss) - Fits compact swatches, font samples and page controls into a responsive grid.
      - [`style-fields.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/style-fields/style-fields.spec.ts) - Checks linked and independent margin changes. Tests initial saved font selection and resetting a local token.
    - `preview/`
      - [`preview.html`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.html) - Connects the labeled text field to the change event and passes the current title into `tf-heading`.
      - [`preview.scss`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.scss) - Styles the input, keyboard focus outline and preview panel. Uses `--resume-ink` for its border.
      - [`preview.spec.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.spec.ts) - Checks the accessible label and verifies that editing emits the new value while leaving the supplied title unchanged.
      - [`preview.ts`](../../../../../../frontend/projects/design-studio/src/lib/preview/preview.ts) - Defines `tf-preview` with a required title, a `titleChange` output and the imported `Heading` renderer.
  - [`public-api.ts`](../../../../../../frontend/projects/design-studio/src/public-api.ts) - Exports the studio, design types and sample heading preview.
- [`tsconfig.lib.json`](../../../../../../frontend/projects/design-studio/tsconfig.lib.json) - Enables declaration output for `design-studio` and excludes its specs from the library build.
- [`tsconfig.spec.json`](../../../../../../frontend/projects/design-studio/tsconfig.spec.json) - Includes `design-studio` test sources and Vitest globals in a separate compilation.
