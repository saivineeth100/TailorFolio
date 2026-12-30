# Shared files in `frontend/`

Start here for build targets, import rules, shared styles, dependency versions and tooling.

- [`.editorconfig`](../../../../../frontend/.editorconfig) - Sets the frontend's UTF-8, LF, two-space indentation and TypeScript single-quote conventions.
- [`.gitignore`](../../../../../frontend/.gitignore) - Excludes local npm dependencies, Angular caches, compiled output, coverage and editor artifacts.
- [`.nvmrc`](../../../../../frontend/.nvmrc) - Selects Node.js 26.15.1 for local version managers and the verification workflow.
- [`.prettierrc`](../../../../../frontend/.prettierrc) - Sets the 100-column format, single quotes and Angular template parser used in the Prettier check.
- [`angular.json`](../../../../../frontend/angular.json) - Maps the two apps and four libraries to build and test targets. Sets the editor base URL to `/admin/` and packages its pinned paper fonts and license notices. The private PDF configuration compiles a separate renderer bundle. The recipient build stages the local PDF viewer worker, WASM assets, and the same paper fonts and notices as the editor.
- [`aspire.proxy.cjs`](../../../../../frontend/aspire.proxy.cjs) - Forwards requests from the public dev origin to the private app under `/admin/` and to the API under `/v1/`.
- [`check-boundaries.mjs`](../../../../../frontend/check-boundaries.mjs) - Parses TypeScript imports and exports, checks strict settings and rejects deep imports, cross-project relative paths and owner libraries in the recipient app.
- [`check-components.mjs`](../../../../../frontend/check-components.mjs) - Exercises component output and measures physical columns and font fallbacks in isolated Chromium. Verifies pagination and extracted PDF reading order on both paper sizes.
- [`check-output.mjs`](../../../../../frontend/check-output.mjs) - Launches the pinned browser from an isolated directory and invokes Poppler on the PDF bytes supplied by a check.
- [`check-fork.mjs`](../../../../../frontend/check-fork.mjs) - Exercises workspace widths, keyboard access to print settings, reorder, preview order, keyboard inspection, revision approval and delivery actions. Exercises component authoring, drag insertion, undo, in-context preview, save payload isolation, application and reopening. Covers canvas editing across records, pane toggles, component drops, zoom, print preview and tree collapse. Checks narrow screen scrolling, inline Studio preview, discard, validation and save, panel collapse, sibling drag ordering, color reset and design undo/redo. Opens the Blocks view for drag ordering. Checks that hiding Structure leaves the selected properties available.
- [`check-hosted.mjs`](../../../../../frontend/check-hosted.mjs) - Checks hosted web and PDF pages, keyboard page navigation, explicit attachment requests and withdrawal in Chromium.
- [`check-public.mjs`](../../../../../frontend/check-public.mjs) - Checks the frozen recipient fixture and optionally compares the live seeded public homepage in Chromium for fitted paper columns, mobile and print reading order, and labeled keyboard navigation.
- [`check-studio.mjs`](../../../../../frontend/check-studio.mjs) - Exercises live theme preview and comparing, canceling, undoing, placing content, saving and reopening a layout on phone and desktop. Waits for the visible sample thumbnail, verifies placement in the trial and in live view after applying a layout and checks first-page column flow. Checks long-document section jumps, reverse selection, section dragging, undo and block search. Checks hover placement, pane order and dropping into an empty sidebar.
- [`check-profile.mjs`](../../../../../frontend/check-profile.mjs) - Checks the compiled mobile editor in Chromium with synthetic save failure and retry responses. Verifies mobile creation, copy retries, private covers and account switching.
- [`check-print.mjs`](../../../../../frontend/check-print.mjs) - Prints the Q02 fixture once in isolated Chromium and inspects the text order and embedded Unicode font subsets in the same PDF.
- [`print-fonts.mjs`](../../../../../frontend/print-fonts.mjs) - Queries actual Chromium font usage for measured fragments and reports approved substitution or unsupported text by opaque handle.
- [`eslint.config.mjs`](../../../../../frontend/eslint.config.mjs) - Applies the recommended JavaScript, TypeScript and Angular rules and checks inline and external templates for accessibility.
- [`package-lock.json`](../../../../../frontend/package-lock.json) - Pins the resolved npm dependency tree and integrity values used by `npm ci`.
- [`package.json`](../../../../../frontend/package.json) - Declares npm scripts, package manager, Angular runtime, compiler, CLI, test tools, exact print browser and font dependencies and compatible TypeScript range.
- `public/`
  - [`favicon.svg`](../../../../../frontend/public/favicon.svg) - Supplies the shared green tab icon for the editor and recipient pages.
- [`styles.scss`](../../../../../frontend/styles.scss) - Loads local Inter for the application and shares workspace colors, the TailorFolio mark and print background. Document colors and fonts come from the resume.
- [`tsconfig.json`](../../../../../frontend/tsconfig.json) - Enables strict TypeScript and template checks, maps library imports to built public entry points and lists the project configurations.

- [print-runtime.mjs](../../../../../frontend/print-runtime.mjs) - Launches pinned Chromium with a private extraction directory and runs bounded Poppler inspection.
- [render-pdf.mjs](../../../../../frontend/render-pdf.mjs) - Serves only approved input and local assets inside the offline worker browser, then verifies page geometry, text and each actual PDF annotation against its approved link slot.
- [check-resume-output.mjs](../../../../../frontend/check-resume-output.mjs) - Compares editor review, hosted recipient and staged PDF output after the expected script fonts are used. Records synthetic visual and semantic evidence.
- [output-corpus.mjs](../../../../../frontend/output-corpus.mjs) - Builds synthetic documents for each starter, script and paper size using the recipe's column type and weights.
- [check-pdf-worker.mjs](../../../../../frontend/check-pdf-worker.mjs) - Exercises the staged PDFs through the .NET worker with paper sizes, styled record geometry, multilingual text, replay and invalid input. Compares web links and annotated rectangles across clean and separate redirect copies. Simulates an unavailable consent notice and checks for unexpected requests.
- [check-delivery.mjs](../../../../../frontend/check-delivery.mjs) - Exercises actual packaged API delivery, frozen PDF bytes, protected ranges, redirects and withdrawal in the built recipient viewer.
