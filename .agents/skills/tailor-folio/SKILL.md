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
- [Workspace files](references/inventory-workspace.md) · 7 files
- [TailorFolio.Api](references/inventory-d80dff0bc65634ec.md) · `backend/src/TailorFolio.Api/` · 6 files
- [TailorFolio.Application](references/inventory-c297ae81be05a2e2.md) · `backend/src/TailorFolio.Application/` · 4 files
- [TailorFolio.Contracts](references/inventory-8fa8f33b1dc47132.md) · `backend/src/TailorFolio.Contracts/` · 3 files
- [TailorFolio.Domain](references/inventory-c6df12184c47460f.md) · `backend/src/TailorFolio.Domain/` · 3 files
- [TailorFolio.Infrastructure](references/inventory-4be8899064172681.md) · `backend/src/TailorFolio.Infrastructure/` · 2 files
- [TailorFolio.Mcp](references/inventory-3c9f989d9940f04d.md) · `backend/src/TailorFolio.Mcp/` · 6 files
- [TailorFolio.Persistence](references/inventory-6c5850ae3d94771a.md) · `backend/src/TailorFolio.Persistence/` · 10 files
- [TailorFolio.Public](references/inventory-3731a622fd71bd75.md) · `backend/src/TailorFolio.Public/` · 6 files
- [TailorFolio.RenderWorker](references/inventory-6ca82312ddc482f0.md) · `backend/src/TailorFolio.RenderWorker/` · 3 files
- [TailorFolio.ResumeEngine](references/inventory-9b2e7a905d210856.md) · `backend/src/TailorFolio.ResumeEngine/` · 3 files
- [TailorFolio.Worker](references/inventory-48e7989c485ec884.md) · `backend/src/TailorFolio.Worker/` · 3 files
- [TailorFolio.Api.IntegrationTests](references/inventory-37f32182ac887c7f.md) · `backend/tests/TailorFolio.Api.IntegrationTests/` · 4 files
- [TailorFolio.Api.UnitTests](references/inventory-bb355dc622bb9bfb.md) · `backend/tests/TailorFolio.Api.UnitTests/` · 4 files
- [TailorFolio.Application.UnitTests](references/inventory-998e31dd2dc9d396.md) · `backend/tests/TailorFolio.Application.UnitTests/` · 4 files
- [TailorFolio.Contracts.UnitTests](references/inventory-9747f4d3d2fd11a9.md) · `backend/tests/TailorFolio.Contracts.UnitTests/` · 4 files
- [TailorFolio.Domain.UnitTests](references/inventory-96932949c4e7d283.md) · `backend/tests/TailorFolio.Domain.UnitTests/` · 4 files
- [TailorFolio.Infrastructure.UnitTests](references/inventory-8c80a8f262a8d82f.md) · `backend/tests/TailorFolio.Infrastructure.UnitTests/` · 4 files
- [TailorFolio.Mcp.IntegrationTests](references/inventory-f7b5a5636c7566d8.md) · `backend/tests/TailorFolio.Mcp.IntegrationTests/` · 4 files
- [TailorFolio.Mcp.UnitTests](references/inventory-96f3f6eb0a67ce82.md) · `backend/tests/TailorFolio.Mcp.UnitTests/` · 4 files
- [TailorFolio.Persistence.UnitTests](references/inventory-2bf49df8ff9d42cd.md) · `backend/tests/TailorFolio.Persistence.UnitTests/` · 4 files
- [TailorFolio.Public.UnitTests](references/inventory-5cce2f1b75396da1.md) · `backend/tests/TailorFolio.Public.UnitTests/` · 4 files
- [TailorFolio.RenderWorker.UnitTests](references/inventory-2c763145197c2362.md) · `backend/tests/TailorFolio.RenderWorker.UnitTests/` · 4 files
- [TailorFolio.ResumeEngine.UnitTests](references/inventory-2148bce9b1c368b9.md) · `backend/tests/TailorFolio.ResumeEngine.UnitTests/` · 4 files
- [TailorFolio.Worker.UnitTests](references/inventory-4811b1d3351fb864.md) · `backend/tests/TailorFolio.Worker.UnitTests/` · 4 files
<!-- /verified-map -->
