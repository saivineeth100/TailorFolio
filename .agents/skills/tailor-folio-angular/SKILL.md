---
name: tailor-folio-angular
description: "Find, build, review and test TailorFolio’s Angular frontend. Use for CLI generation, TypeScript, shared components, themes, editing, public rendering and maintaining the Markdown file guides."
---

# Tailor Folio Angular

Use this skill for the frontend. For shared API, authorization or MCP behavior, also invoke `$tailor-folio`.

## Find code

Use the [frontend directory tree](#directory-tree) to choose a project. Each Markdown guide links to source files and explains their behavior. For changes across projects, start with the [task guide](../../../docs/CODEMAP.md#find-code-by-task). Confirm the current implementation before editing.

## Work from verified evidence

- Apply the [shared coding standards](../../../AGENTS.md#shared-coding-standards) when writing or reviewing code.
- Read [Angular rules](references/angular.md) for workspace, component and UI changes. Read [TypeScript rules](references/typescript.md) for data handling, state, contracts and tests. Check the actual workspace configuration, project roots and public entry points before choosing a target.
- Route work to the narrowest owning feature or reusable library. Keep general controls independent of account and resume data. Keep reusable renderers deterministic and independent of owner services. Never create an Angular component manually.
- Apply app and resume themes separately. Preserve independent overrides, source bindings, reading order, accessible controls and output compatibility. Keep a tailored field linked to exactly one corresponding master field, including summary to summary.
- Verify the affected library and consuming applications. Test both edit and read paths when changing a reusable component. Follow the shared guide's evidence and commit rules.

## Maintain the directory tree

Follow the [map update instructions](../../../docs/CODEMAP.md#update-a-guide) whenever a file moves or its responsibility changes. Run [structure.py](scripts/structure.py) against the staged frontend files. Keep each explanation in the linked Markdown guide. The project summaries below come from those guides.

## Directory tree

<!-- verified-map -->
- `frontend/`
  - `projects/`
    - [`core/`](references/tree/projects/core.md) — Reads the owner catalog and validates incoming JSON before exposing component metadata.
    - [`design-studio/`](references/tree/projects/design-studio.md) — Owns the editable section heading field and previews it using the shared renderer.
    - [`editor/`](references/tree/projects/editor.md) — Owns the live title, reset behavior and editor-only preview theme.
    - [`recipient/`](references/tree/projects/recipient.md) — Displays the independent read-only résumé sample and adapts the page for printing.
    - [`resume-components/`](references/tree/projects/resume-components.md) — Renders the same semantic heading in the editor preview and the recipient sample.
    - [`ui-kit/`](references/tree/projects/ui-kit.md) — Provides the accessible action button used to reset the editor sample.
  - [`Shared files`](references/tree/workspace.md) — Start here for build targets, import rules, shared styles, dependency versions and tooling.
<!-- /verified-map -->
