---
name: tailor-folio-angular
description: "Build, review and test TailorFolio's Angular frontend and TypeScript. Use for Angular CLI generation, reusable UI and resume components, themes, the editor, public rendering, frontend folder changes and maintaining the verified frontend inventory."
---

# Tailor Folio Angular

Use this skill for the frontend. For shared API, authorization or MCP behavior, also invoke `$tailor-folio`.

## Work from verified evidence

- Apply the [shared coding standards](../../../AGENTS.md#shared-coding-standards) when writing or reviewing code.
- Read [Angular rules](references/angular.md) for workspace, component and UI changes. Read [TypeScript rules](references/typescript.md) for data handling, state, contracts and tests. Check the actual workspace configuration, project roots and public entry points before choosing a target.
- Route work to the narrowest owning feature or reusable library. Keep general controls independent of account and resume data. Keep reusable renderers deterministic and independent of owner services. Never create an Angular component manually.
- Apply app and resume themes separately. Preserve independent overrides, source bindings, reading order, accessible controls and output compatibility. Keep a tailored field linked to exactly one corresponding master field, including summary to summary.
- Verify the affected library and consuming applications. Test both edit and read paths when changing a reusable component. Follow the shared guide's evidence and commit rules.

## Maintain the map

Read the root agent guide and inspect the actual changes before editing. Locate the application root and the folder for this side. Treat recorded paths as a snapshot. Never create a project, file or component just to match an entry.

1. Compare initial and final status, including new files, deleted paths, renames, test files, migrations and configuration. Review the staged names and project membership. Include every intended structural change. Leave unrelated files unstaged.
2. Open the installed skill's editable source by its exact name. Use [structure.py](scripts/structure.py) there. Run `python3 scripts/structure.py /absolute/application/root --scope actual-folder` from this skill directory. The check reads Git's index. Use the verified relative folder, including any parent directories. Resolve unrelated staged structure or sensitive paths before saving. Never point this at the planning folder or the skill itself.
3. Exit 1 with changed or obsolete inventory entries or a changed SKILL.md means drift. Review the proposed scope, then repeat with `--write` and recheck for exit 0. An empty scope is guarded. Use `--allow-empty` only after confirming the last tracked file was intentionally removed. Other errors require investigation. For unsupported layouts or a missing Git index, compare the verified tree manually and maintain equivalent links. Do not erase a valid map because access failed.
4. Keep one link per actual project folder and a separate shared-file list. Update nearby ownership or rule text if responsibilities changed. Exclude generated build outputs, caches, credentials, personal data and private path names. Retain tracked source, tests, lockfiles and migrations. Keep hand-written notes outside generated blocks and inventories.
5. Check relative links and remove obsolete entries. Validate and save this updated personal skill through the available skill workflow in the same task. Verify the saved version. If saving is unavailable, report outstanding paths and preserve a pending tracker entry. Never claim the map was updated without checking. For a cross-stack move update both skills.

## Verified structure

<!-- verified-map -->
No verified frontend projects or files yet.
<!-- /verified-map -->
