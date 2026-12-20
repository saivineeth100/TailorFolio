# TailorFolio code map

Open the [backend tree](../.agents/skills/tailor-folio/SKILL.md#directory-tree) for C#, PostgreSQL and MCP or the [frontend tree](../.agents/skills/tailor-folio-angular/SKILL.md#directory-tree) for Angular and TypeScript. Each project has a Markdown guide with nested folders, a link to each file and a description of what it does.

## Find code by task

| Task | Start here | Follow the behavior | Check the result |
|---|---|---|---|
| Change the heading text or reset action | [Editor state and template](../.agents/skills/tailor-folio-angular/references/tree/projects/editor.md) | [Preview input and output](../.agents/skills/tailor-folio-angular/references/tree/projects/design-studio.md) and [action button](../.agents/skills/tailor-folio-angular/references/tree/projects/ui-kit.md) | [Edit and reset test](../frontend/projects/editor/src/app/app.spec.ts) |
| Change heading semantics or wrapping | [Shared heading renderer](../.agents/skills/tailor-folio-angular/references/tree/projects/resume-components.md) | [Recipient markup and print styles](../.agents/skills/tailor-folio-angular/references/tree/projects/recipient.md) | [Text escaping](../frontend/projects/resume-components/src/lib/primitives/heading/heading.spec.ts) and [read-only rendering](../frontend/projects/recipient/src/app/app.spec.ts) |
| Debug a missing catalog component | [HTTP controller](../backend/src/TailorFolio.Api/Controllers/DesignsController.cs) or [MCP tool](../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) | [Shared query](../backend/src/TailorFolio.Application/Catalog/ListComponents.cs), [PostgreSQL reader](../backend/src/TailorFolio.Persistence/Catalog/ComponentCatalog.cs) and [supported versions](../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) | [Filtering and cancellation](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Application.UnitTests.md) |
| Change the catalog response | [Response records](../backend/src/TailorFolio.Contracts/Catalog/ComponentList.cs) | [Angular client and runtime validation](../.agents/skills/tailor-folio-angular/references/tree/projects/core.md) | [JSON contract](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Contracts.UnitTests.md) and [client projection](../frontend/projects/core/src/lib/catalog.spec.ts) |
| Investigate 401 or 403 responses | [API cookie policy](../backend/src/TailorFolio.Api/Program.cs) or [MCP bearer policy](../backend/src/TailorFolio.Mcp/Program.cs) | Both hosts require `catalog.read` before running the query. | [API integration tests](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Api.IntegrationTests.md) and [MCP integration tests](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Mcp.IntegrationTests.md) |
| Change the catalog schema | [Component key](../backend/src/TailorFolio.Domain/Catalog/ComponentKey.cs) | [EF mapping, migrations and registration](../.agents/skills/tailor-folio/references/tree/src/TailorFolio.Persistence.md) | [Model test](../backend/tests/TailorFolio.Persistence.UnitTests/Catalog/CatalogContextTests.cs) and [disposable database harness](../scripts/test-backend.sh) |
| Diagnose a build or dependency failure | [Shared .NET settings](../.agents/skills/tailor-folio/references/tree/workspace.md) or [Angular workspace](../.agents/skills/tailor-folio-angular/references/tree/workspace.md) | [Project references](../scripts/check-backend.py) and [import boundaries](../frontend/check-boundaries.mjs) | [Full verification](../scripts/verify.sh) |

The sample editor currently keeps its title in a local signal. The recipient sample renders independent content. Neither page loads catalog data from the API yet.

## Shared files

- [`AGENTS.md`](../AGENTS.md) — Sets project-wide coding, testing and skill selection rules.
- [`README.md`](../README.md) — Explains local startup, verification and explicit database migration.
- [`.editorconfig`](../.editorconfig) — Defines shared whitespace and C# formatting conventions.
- [`.gitattributes`](../.gitattributes) — Normalizes text line endings and identifies binary assets.
- [`.gitignore`](../.gitignore) — Keeps build artifacts, local settings and credentials out of Git.
- `.github/workflows/`
  - [`verify.yml`](../.github/workflows/verify.yml) — Installs the pinned SDKs and runs verification on pushes and pull requests.
- `scripts/`
  - [`verify.sh`](../scripts/verify.sh) — Runs repository checks, locked restores, builds, formatting and test suites.
  - [`check-ignore.sh`](../scripts/check-ignore.sh) — Checks Git exclusions and ensures source, migrations and lockfiles are trackable.
  - [`check-backend.py`](../scripts/check-backend.py) — Validates solution membership, project dependencies and central package policy.
  - [`test-backend.sh`](../scripts/test-backend.sh) — Starts disposable PostgreSQL, applies migrations, checks for model drift and runs the .NET suite.
  - [`check-results.py`](../scripts/check-results.py) — Reads TRX reports and fails on missing test projects or unsuccessful results.
  - [`skill_maps.py`](../scripts/skill_maps.py) — Groups staged files by project, renders the linked directory trees and preserves Markdown descriptions.
  - [`test_skill_maps.py`](../scripts/test_skill_maps.py) — Exercises map updates in temporary Git repositories and checks repository navigation links.
- `docs/`
  - [`01-PRODUCT.md`](01-PRODUCT.md) — Defines user outcomes, requirements and acceptance scenarios.
  - [`02-ARCHITECTURE.md`](02-ARCHITECTURE.md) — Describes storage boundaries, consistency, recovery and failure modes. The roadmap supersedes its stack choices.
  - [`03-RESUME-ENGINE.md`](03-RESUME-ENGINE.md) — Specifies bindings, layouts, design tokens and rendering behavior.
  - [`04-INTEGRATIONS.md`](04-INTEGRATIONS.md) — Specifies matching, MCP, delivery and analytics contracts.
  - [`05-ROADMAP.md`](05-ROADMAP.md) — Orders implementation work and defines dependency and evidence requirements.
  - [`TRACKER.md`](TRACKER.md) — Records the verified milestone and where to resume after review.
  - `CODEMAP.md` — Connects tasks to implementation files, tests and this maintenance workflow.

## Skill files

| Purpose | Backend | Frontend |
|---|---|---|
| Select the right project and open its annotated Markdown guide | [SKILL.md](../.agents/skills/tailor-folio/SKILL.md) | [SKILL.md](../.agents/skills/tailor-folio-angular/SKILL.md) |
| Read language and testing rules | [C#](../.agents/skills/tailor-folio/references/csharp.md) | [TypeScript](../.agents/skills/tailor-folio-angular/references/typescript.md) |
| Check framework-specific requirements | [ASP.NET Core](../.agents/skills/tailor-folio/references/aspnet-core.md) | [Angular](../.agents/skills/tailor-folio-angular/references/angular.md) |
| Check or refresh the directory tree for one side | [structure.py](../.agents/skills/tailor-folio/scripts/structure.py) | [structure.py](../.agents/skills/tailor-folio-angular/scripts/structure.py) |
| Configure display name, prompt and activation | [openai.yaml](../.agents/skills/tailor-folio/agents/openai.yaml) | [openai.yaml](../.agents/skills/tailor-folio-angular/agents/openai.yaml) |
| Supply the skill picker icon | [icon.svg](../.agents/skills/tailor-folio/assets/icon.svg) | [icon.svg](../.agents/skills/tailor-folio-angular/assets/icon.svg) |

## Update a guide

1. Review the changes and stage only intended application paths. Exclude caches, generated builds, credentials, personal data and sensitive paths. Keep tracked tests, migrations and locks. The scripts use the Git index for file membership and the working Markdown files for descriptions. Run the relevant command from the repository root.

   ```bash
   python3 -B .agents/skills/tailor-folio/scripts/structure.py "$PWD"
   python3 -B .agents/skills/tailor-folio-angular/scripts/structure.py "$PWD"
   ```

2. For added, moved or deleted files, review the reported changes and rerun the relevant command with `--write`. The script preserves descriptions by linked path and carries them across staged renames Git detects within that side. Review removed entries before saving. Use `--allow-empty` only after confirming the last tracked file was deliberately removed.
3. In the affected `references/tree/**/*.md` guide, replace each `TODO` with a concrete explanation. The first paragraph describes the project and appears in the skill index. Each file gets one line explaining its behavior, important symbol or test assertion after the dash. Update that text when behavior changes even if the filename stays the same. Keep implementation details accurate by reading the file.
4. Rerun with `--write` to refresh project summaries, then run without it. Exit 1 means changes or missing descriptions remain. Resolve any other error before saving. Stage the guides and skill index with the source changes. Update this page if a task entry point or shared file moves.
