---
name: tailor-folio
description: "Implement, review and test the TailorFolio backend in C#, ASP.NET Core, EF Core, Identity and MCP. Use for backend file or project changes, schema migrations, rendering workers and updating the verified backend inventory."
---

# Tailor Folio

Use this skill for the backend only. For a contract change involving the editor also invoke `$tailor-folio-angular`.

## Work from verified evidence

- Apply the [shared coding standards](../../../AGENTS.md#shared-coding-standards) when writing or reviewing code.
- Read [C# rules](references/csharp.md) for all backend work. Read [ASP.NET Core rules](references/aspnet-core.md) for controllers, Identity, dependency injection, EF Core, public access and MCP. Inspect the relevant solution and project references before choosing a location.
- Keep domain policy independent of transport and infrastructure. Isolate persistence from external service adapters. Place a capability with its owning code and corresponding tests. Use existing naming and central configuration.
- Keep a tailored value tied to one matching master field. Preserve protected facts, separate local wording, locks, sibling drafts and issued revisions. Never combine independent achievements into a rewrite. Filter permissions before retrieval, projection, counts and model calls.
- For each new behavior, test success and a meaningful denial or failure. Run the affected unit and integration suites and verify nonzero discovery. Follow the shared guide's commit and evidence rules.

## Maintain the map

Read the root agent guide and inspect the actual changes before editing. Locate the application root and the folder for this side. Treat recorded paths as a snapshot. Never create a project, file or component just to match an entry.

1. Compare initial and final status, including new files, deleted paths, renames, test files, migrations and configuration. Review the staged names and project membership. Include every intended structural change. Leave unrelated files unstaged.
2. Open the installed skill's editable source by its exact name. Use [structure.py](scripts/structure.py) there. Run `python3 scripts/structure.py /absolute/application/root --scope actual-folder` from this skill directory. The check reads Git's index. Use the verified relative folder, including any parent directories. Resolve unrelated staged structure or sensitive paths before saving. Never point this at the planning folder or the skill itself.
3. Exit 1 with changed or obsolete inventory entries or a changed SKILL.md means drift. Review the proposed scope, then repeat with `--write` and recheck for exit 0. An empty scope is guarded. Use `--allow-empty` only after confirming the last tracked file was intentionally removed. Other errors require investigation. For unsupported layouts or a missing Git index, compare the verified tree manually and maintain equivalent links. Do not erase a valid map because access failed.
4. Keep one link per actual project folder and a separate shared-file list. Update nearby ownership or rule text if responsibilities changed. Exclude generated build outputs, caches, credentials, personal data and private path names. Retain tracked source, tests, lockfiles and migrations. Keep hand-written notes outside generated blocks and inventories.
5. Check relative links and remove obsolete entries. Validate and save this updated personal skill through the available skill workflow in the same task. Verify the saved version. If saving is unavailable, report outstanding paths and preserve a pending tracker entry. Never claim the map was updated without checking. For a cross-stack move update both skills.

## Verified structure

<!-- verified-map -->
No verified backend projects or files yet.
<!-- /verified-map -->
