---
name: tailor-folio-angular
description: "Find, build, review and test TailorFolio's Angular frontend. Use for CLI generation, TypeScript, shared components, themes, editing, public rendering and maintaining the Markdown file guides."
---

# Tailor Folio Angular

Use this skill for the frontend. For shared API, authorization or MCP behavior, also invoke `$tailor-folio`.

## Find code

Use the [frontend directory tree](#directory-tree) to choose a project. Each Markdown guide links to source files and explains their behavior. For changes across projects, start with the [task guide](../../../docs/CODEMAP.md#find-code-by-task). Confirm the current implementation before editing.

## Work from verified evidence

- Apply the [shared coding standards](../../../AGENTS.md#shared-coding-standards) when writing or reviewing code.
- Keep TypeScript, templates, UI copy, styles, tests and guides ASCII-only. Use `resume` and `section` or `sections`. Run the [review scan](../../../AGENTS.md#review-guidelines) after staging to catch smart punctuation and UTF-8 BOMs. Preserve Unicode when editing and rendering user data.
- Read [Angular rules](references/angular.md) for workspace, component and UI changes. Read [TypeScript rules](references/typescript.md) for data handling, state, contracts and tests. Check the actual workspace configuration, project roots and public entry points before choosing a target.
- Route work to the narrowest owning feature or reusable library. Keep general controls independent of account and resume data. Keep reusable renderers deterministic and independent of owner services. Never create an Angular component manually.
- Apply app and resume themes separately. Preserve independent overrides, source bindings, reading order, accessible controls and output compatibility. Keep a tailored field linked to exactly one corresponding master field, including summary to summary.
- Verify the affected library and consuming applications. Test both edit and read paths when changing a reusable component. Follow the shared guide's evidence and commit rules.
- Follow [pull request verification](../../../AGENTS.md#pull-request-verification) for the target branch, CI, Codex review and integration on main.

## Maintain the directory tree

Edit the [Markdown guides](../../../docs/CODEMAP.md#update-a-guide) directly as you change frontend code. Explain what each component, template, stylesheet, service and spec contributes. Keep the project links and summaries below current.

## Directory tree

- `frontend/`
  - `projects/`
    - [`core/`](references/tree/projects/core.md) - Validates account, session, role, print setting and owner catalog responses.
    - [`design-studio/`](references/tree/projects/design-studio.md) - Authors draft layouts, company themes and custom component recipes with shared previews.
    - [`editor/`](references/tree/projects/editor.md) - Guards private routes and handles account recovery, roles, print settings and saved profiles and private resume forks.
    - [`recipient/`](references/tree/projects/recipient.md) - Displays the public resume at the site root and adapts the page for printing.
    - [`resume-components/`](references/tree/projects/resume-components.md) - Renders typed resume pages and section headings in both applications.
    - [`ui-kit/`](references/tree/projects/ui-kit.md) - Provides accessible text fields and action buttons for Angular consumers.
  - [`Shared files`](references/tree/workspace.md) - Start here for build targets, import rules, shared styles, dependency versions and tooling.
