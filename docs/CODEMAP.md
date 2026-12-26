# TailorFolio code map

Open the [backend tree](../.agents/skills/tailor-folio/SKILL.md#directory-tree) for C#, PostgreSQL and MCP or the [frontend tree](../.agents/skills/tailor-folio-angular/SKILL.md#directory-tree) for Angular and TypeScript. Each project has a Markdown guide with nested folders, a link to each file and a description of what it does.

## Find code by task

| Task | Start here | Follow the behavior | Check the result |
|---|---|---|---|
| Edit wording or review a draft source | [Owner draft API](../backend/src/TailorFolio.Api/Controllers/DraftsController.cs) | [Versioned draft commands](../backend/src/TailorFolio.Persistence/Drafts/DraftEditing.cs) | [Draft integration tests](../backend/tests/TailorFolio.Api.IntegrationTests/Drafts.cs) and [usage](DEVELOPMENT.md#draft-edits-and-source-review-b07) |
| Create, fork or compare private drafts | [Owner draft API](../backend/src/TailorFolio.Api/Controllers/DraftsController.cs) | [Draft store](../backend/src/TailorFolio.Persistence/Drafts/DraftStore.cs) and [field bindings](../backend/src/TailorFolio.Domain/Resumes/FieldBinding.cs) | [PostgreSQL integration tests](../backend/tests/TailorFolio.Api.IntegrationTests/Drafts.cs) and [usage](DEVELOPMENT.md#independent-drafts-b06) |
| Search authorized evidence | [Owner search](../backend/src/TailorFolio.Api/Controllers/ContextController.cs) | [Current permissions and data](../backend/src/TailorFolio.Persistence/Identity/EvidenceSearch.cs) and [ranking](../backend/src/TailorFolio.Application/Matching/Ranking.cs) | [Ranking tests](../backend/tests/TailorFolio.Application.UnitTests/Matching/RankingTests.cs) and [database isolation](../backend/tests/TailorFolio.Api.IntegrationTests/Grants.cs) |
| Interpret job requirements | [Owner context API](../backend/src/TailorFolio.Api/Controllers/ContextController.cs) | [Manual and parsed criteria](../backend/src/TailorFolio.Application/Matching/InterpretRequirements.cs) and [local parser](../backend/src/TailorFolio.Application/Matching/LocalJobParser.cs) | [Fixture checks](../backend/tests/TailorFolio.Mcp.IntegrationTests/OfflineFixtures.cs) and [usage](DEVELOPMENT.md#offline-integration-fixtures) |
| Save a job or preview a tag merge | [Matching operations](../backend/src/TailorFolio.Application/Matching/IMatchingContext.cs) | [Vocabulary](../backend/src/TailorFolio.Domain/Matching/Vocabulary.cs) and [version store](../backend/src/TailorFolio.Persistence/Matching/MatchingStore.cs) | [Owner isolation, competing changes and undo](../backend/tests/TailorFolio.Api.IntegrationTests/Matching.cs) |
| Reopen a master profile | [Profile operations](../backend/src/TailorFolio.Application/Profiles/IProfiles.cs) | [Field rules](../backend/src/TailorFolio.Domain/Profiles/ProfileRules.cs) and [scoped versions](../backend/src/TailorFolio.Persistence/Profiles/ProfileStore.cs) | [Profile isolation, history and retries](../backend/tests/TailorFolio.Api.IntegrationTests/Profiles.cs) |
| Recover a workspace edit | [HTTP operations](../backend/src/TailorFolio.Api/Controllers/OperationsController.cs) | [Batch rules](../backend/src/TailorFolio.Application/Operations/Commands.cs) and [EF Core writes](../backend/src/TailorFolio.Persistence/Operations/OperationsStore.cs) and [PostgreSQL locks](../backend/src/TailorFolio.Persistence/Operations/PostgresOperations.cs) | [Concurrent revocation, replay and isolation](../backend/tests/TailorFolio.Api.IntegrationTests/Operations.cs) |
| Trace follow-up work | [Queue batch](../backend/src/TailorFolio.Api/QueueBatch.cs) and [processor](../backend/src/TailorFolio.Application/Operations/Processor.cs) | [Application queue](../backend/src/TailorFolio.Application/Operations/IWorkQueue.cs) and [PostgreSQL leases](../backend/src/TailorFolio.Persistence/Operations/WorkQueue.cs) | [Processing failures](../backend/tests/TailorFolio.Worker.UnitTests/ProcessingTests.cs) and [recovery instructions](DEVELOPMENT.md#recover-a-workspace-change) |
| Start the development stack | [Aspire setup](DEVELOPMENT.md#run-locally-with-aspire) | [AppHost resources](../.agents/skills/tailor-folio/references/tree/dev/TailorFolio.AppHost.md) and [development proxy](../frontend/aspire.proxy.cjs) | Check the dashboard, migration exit code and local HTTP responses. [Boundary checks](../scripts/check-backend.py) keep Aspire out of production projects. |
| Investigate a rejected resume rewrite | [Field binding](../backend/src/TailorFolio.Domain/Resumes/FieldBinding.cs) | [Bound field](../backend/src/TailorFolio.ResumeEngine/Resumes/BoundField.cs) checks the exact source and lock. [Original local text](../backend/src/TailorFolio.ResumeEngine/Resumes/ResumeOnlyField.cs) has its own type. | [Two drafts and invalid sources](../backend/tests/TailorFolio.ResumeEngine.UnitTests/Resumes/BoundFieldTests.cs) |
| Trace a field or link across placements | [Field identities](../backend/src/TailorFolio.Domain/Resumes/FieldIdentities.cs) | [Node, placement and link keys](../backend/src/TailorFolio.Domain/Resumes/DesignIdentities.cs) | [Identity checks](../backend/tests/TailorFolio.Domain.UnitTests/Resumes/IdentityTests.cs) |
| Verify owner isolation | [Two-account tests](../backend/tests/TailorFolio.Api.IntegrationTests/Isolation.cs) | [Test-only fields and assets](../backend/tests/TailorFolio.Api.IntegrationTests/PrivateSamplesController.cs) and [denial logging](../backend/src/TailorFolio.Api/Program.cs) | [Log scanner](../backend/tests/TailorFolio.Api.IntegrationTests/PrivacyLog.cs) and [role races](../backend/tests/TailorFolio.Api.IntegrationTests/Accounts.cs) |
| Trace private page access | [Workspace routes](../frontend/projects/editor/src/app/app.routes.ts) | [Cookie and role checks](../backend/src/TailorFolio.Api/Controllers/PageAccessController.cs) | [Route tests](../frontend/projects/editor/src/app/access/access.spec.ts) and [API tests](../backend/tests/TailorFolio.Api.IntegrationTests/CatalogTests.cs) |
| Choose draft sources or review tags | [Job and source picker](../frontend/projects/editor/src/app/source-picker/source-picker.ts) | [Owner context API](../backend/src/TailorFolio.Api/Controllers/ContextController.cs) and [eligible sources](../frontend/projects/editor/src/app/source-picker/sources.ts) | [Picker tests](../frontend/projects/editor/src/app/source-picker/source-picker.spec.ts) and [HTTP isolation](../backend/tests/TailorFolio.Api.IntegrationTests/Matching.cs) |
| Edit a draft heading or reset it | [Draft workspace](../.agents/skills/tailor-folio-angular/references/tree/projects/editor.md) | [Preview input and output](../.agents/skills/tailor-folio-angular/references/tree/projects/design-studio.md) and [action button](../.agents/skills/tailor-folio-angular/references/tree/projects/ui-kit.md) | [Edit and reset test](../frontend/projects/editor/src/app/workspace/workspace.spec.ts) |
| Change heading semantics or wrapping | [Shared heading renderer](../.agents/skills/tailor-folio-angular/references/tree/projects/resume-components.md) | [Recipient markup and print styles](../.agents/skills/tailor-folio-angular/references/tree/projects/recipient.md) | [Text escaping](../frontend/projects/resume-components/src/lib/primitives/heading/heading.spec.ts) and [read-only rendering](../frontend/projects/recipient/src/app/app.spec.ts) |
| Debug a missing catalog component | [HTTP controller](../backend/src/TailorFolio.Api/Controllers/DesignsController.cs) or [MCP tool](../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) | [Shared query](../backend/src/TailorFolio.Application/Catalog/ListComponents.cs), [PostgreSQL reader](../backend/src/TailorFolio.Persistence/Catalog/ComponentCatalog.cs) and [supported versions](../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) | [Filtering and cancellation](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Application.UnitTests.md) |
| Change the catalog response | [Response records](../backend/src/TailorFolio.Contracts/Catalog/ComponentList.cs) | [Angular client and runtime validation](../.agents/skills/tailor-folio-angular/references/tree/projects/core.md) | [JSON contract](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Contracts.UnitTests.md) and [client projection](../frontend/projects/core/src/lib/catalog.spec.ts) |
| Review delegated access | [Owner consent](../backend/src/TailorFolio.Api/Controllers/GrantsController.cs) and [MCP access tokens](../backend/src/TailorFolio.Mcp/Registration.cs) | [Action scopes](../backend/src/TailorFolio.Application/Grants/Access.cs) and [live checks](../backend/src/TailorFolio.Persistence/Identity/GrantStore.cs) | [Owner and field tests](../backend/tests/TailorFolio.Api.IntegrationTests/Grants.cs) and [MCP tests](../backend/tests/TailorFolio.Mcp.IntegrationTests/CatalogTests.cs) |
| Investigate 401 or 403 responses | [API cookie policy](../backend/src/TailorFolio.Api/Program.cs) or [MCP bearer policy](../backend/src/TailorFolio.Mcp/Registration.cs) | Both routes require `catalog.read`. MCP also requires active consent for the client and tool. | [API integration tests](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Api.IntegrationTests.md) and [MCP integration tests](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Mcp.IntegrationTests.md) |
| Change the catalog schema | [Component key](../backend/src/TailorFolio.Domain/Catalog/ComponentKey.cs) | [EF mapping, migrations and registration](../.agents/skills/tailor-folio/references/tree/src/TailorFolio.Persistence.md) | [Model test](../backend/tests/TailorFolio.Persistence.UnitTests/Catalog/CatalogContextTests.cs) and [disposable database harness](../scripts/test-backend.sh) |
| Diagnose a print environment failure | [Local setup and asset versions](DEVELOPMENT.md#verify-multilingual-printing) | [Two-page input](../fixtures/print-v1.json) | [Browser, extraction and embedding checks](../frontend/check-print.mjs) |
| Diagnose a build or dependency failure | [Shared .NET settings](../.agents/skills/tailor-folio/references/tree/workspace.md) or [Angular workspace](../.agents/skills/tailor-folio-angular/references/tree/workspace.md) | [Project references](../scripts/check-backend.py) and [import boundaries](../frontend/check-boundaries.mjs) | [Full verification](../scripts/verify.sh) |
| Verify the MCP catalog response | [MCP tools](../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) | [Catalog query](../backend/src/TailorFolio.Application/Catalog/ListComponents.cs) | [SDK discovery and schema validation](../.agents/skills/tailor-folio/references/tree/tests/TailorFolio.Mcp.IntegrationTests.md) |
| Investigate missing acceptance evidence | [Test ownership and redaction](DEVELOPMENT.md#acceptance-evidence) | [Versioned fixture](../fixtures/evidence-v1.json) and [output privacy tests](../scripts/test_evidence.py) | [Report checks](../scripts/test_reports.py) |

The recipient app serves the public resume at `/` without account services. The private app checks access independently for management at `/admin/` and the editor at `/admin/editor/`. [Session checks](../frontend/projects/core/src/lib/account.ts) protect [account management](../frontend/projects/editor/src/app/users/users.ts) and [workspace settings](../frontend/projects/editor/src/app/print-settings/print-settings.ts). The [master profile forms](../frontend/projects/editor/src/app/profile-forms/profile-forms.ts) use the [profile adapter](../frontend/projects/editor/src/app/profile-forms/storage.ts) and [owner API](../backend/src/TailorFolio.Api/Controllers/ProfilesController.cs) to reopen entries and save revisions. [Form tests](../frontend/projects/editor/src/app/profile-forms/profile-forms.spec.ts) cover incomplete entries, duplicate roles and date errors. [Draft snapshots and projection](../frontend/projects/editor/src/app/workflow.ts) supply the same read-only renderer as the independent recipient sample. [Workflow tests](../frontend/projects/editor/src/app/app.spec.ts) check isolation, retry, stale writes and incomplete profiles.

## Shared files

- [`AGENTS.md`](../AGENTS.md) - Sets project-wide coding, testing and skill selection rules.
- [`README.md`](../README.md) - Links to the public resume and explains workspace access.
- [`.editorconfig`](../.editorconfig) - Defines shared whitespace and C# formatting conventions.
- [`.gitattributes`](../.gitattributes) - Normalizes text line endings and identifies binary assets.
- [`.gitignore`](../.gitignore) - Keeps build artifacts, local settings and credentials out of Git.
- `.github/`
  - [`workflows/verify.yml`](../.github/workflows/verify.yml) - Runs one check suite per PR revision targeting main and verifies pushes to main. Tests the published API and worker against disposable PostgreSQL. Packages the users, editor and administration entry pages, requires the isolated print check, checks reports before upload, combines the results into `CI Passed` and deploys verified main builds over SSH.
  - [`dependabot.yml`](../.github/dependabot.yml) - Schedules weekly dependency updates for GitHub Actions, npm and NuGet. Limits routine TypeScript upgrades to patches while Angular and typescript-eslint require 6.0.x.
  - [`pull_request_template.md`](../.github/pull_request_template.md) - Prompts authors to check ASCII text and record tests, privacy impact and rollback steps.
- `deploy/`
  - [`README.md`](../deploy/README.md) - Covers Linux setup, Actions settings, verification and rollback.
  - [`publish.sh`](../deploy/publish.sh) - Publishes the shared host and packages both EF contexts through their latest migrations with the API permission seed.
  - [`send.sh`](../deploy/send.sh) - Verifies the RSA host fingerprint pinned in the workflow and streams the packages and separate setup and worker flags over SSH on port 222.
  - [`setup.sh`](../deploy/setup.sh) - Provisions the native database, systemd unit and HTTPS virtual host on explicit setup.
  - [`api-grants.sql`](../deploy/api-grants.sql) - Applies the API permissions including column-level revocation rights on every deployment.
  - [`readiness.sql`](../deploy/readiness.sql) - Checks profile, matching, draft and client grant tables, permissions and forced isolation before release activation.
  - [`test-package.sh`](../deploy/test-package.sh) - Tests migration rollback, catalog upgrade, grant repair, schema rejection, a worker batch and authenticated profile loading in a disposable database.
  - [`worker.sh`](../deploy/worker.sh) - Reports worker readiness. Explicit installation applies [worker.sql](../deploy/worker.sql) and starts the [service](../deploy/tailorfolio-worker.service) and [timer](../deploy/tailorfolio-worker.timer).
  - [`runtime.sh`](../deploy/runtime.sh) - Selects system ASP.NET Core 11 or installs a checksum-verified private runtime.
  - [`release.sh`](../deploy/release.sh) - Applies migrations and API grants atomically, checks schema readiness, switches versions, verifies worker status, checks the public resume, workspace pages and API responses over HTTPS and rolls back a failed release.
  - [`test.sh`](../deploy/test.sh) - Checks worker installation controls, runtime selection, SSH host key pinning, activation and rollback with simulated network and service commands.
  - [`tailorfolio.service`](../deploy/tailorfolio.service) - Runs the API, MCP and public routes on one loopback socket.
  - [`tailorfolio-http.conf`](../deploy/tailorfolio-http.conf) - Serves ACME challenges and redirects other requests.
  - [`tailorfolio-https.conf`](../deploy/tailorfolio-https.conf) - Serves static files and page directories directly and proxies the backend routes.
- `fixtures/`
  - [`print-v1.json`](../fixtures/print-v1.json) - Supplies two pages of synthetic Latin, Devanagari, Telugu and mixed-script text.
  - [`evidence-v1.json`](../fixtures/evidence-v1.json) - Pins the test environment, two synthetic workspaces, field markers and starting cases for R01 through R05.
  - [`integration-v1.json`](../fixtures/integration-v1.json) - Validated by [offline contract tests](../backend/tests/TailorFolio.Mcp.IntegrationTests/OfflineFixtures.cs). Defines I01 jobs, expected matches and gaps, permitted facts, restricted lookalikes and an insufficient-source result.
  - [`rewrite-request-v1.schema.json`](../fixtures/rewrite-request-v1.schema.json) - Constrains the offline rewrite request to a single source and bounded instructions.
- `scripts/`
  - [`verify.sh`](../scripts/verify.sh) - Runs repository and report checks, locked restores, builds, formatting, test suites, the [mobile save regression](../frontend/check-profile.mjs) and the isolated print stage.
  - [`check-ignore.sh`](../scripts/check-ignore.sh) - Checks Git exclusions and ensures source, migrations and lockfiles are trackable.
  - [`check-backend.py`](../scripts/check-backend.py) - Validates solution membership, development host isolation, project dependencies and central package policy.
  - [`test-backend.sh`](../scripts/test-backend.sh) - Collects coverage for the .NET suite. The [integration fixture](../backend/tests/IntegrationHost.cs) starts PostgreSQL through Aspire and checks migration drift and rollback.
  - [`check-results.py`](../scripts/check-results.py) - Reconciles TRX and JUnit totals with individual results and reports test counts and line coverage by project using plain ASCII separators.
  - [`evidence.py`](../scripts/evidence.py) - Validates workspace IDs and privacy markers, checks markers by audience and scans XML artifacts before upload.
  - [`test_evidence.py`](../scripts/test_evidence.py) - Checks requirement mappings, scenario ownership and regression inputs. Exercises independent fixture loading, invalid marker rejection and output permissions across workspaces.
  - [`test_reports.py`](../scripts/test_reports.py) - Exercises missing, duplicated, skipped and failed results and verifies that diagnostics withhold private test inputs.
  - [`dotnet-coverage.xml`](../scripts/dotnet-coverage.xml) - Limits .NET coverage to application assemblies and excludes migrations and generated code.
  - [`check-security.sh`](../scripts/check-security.sh) - Verifies the workflow syntax and audits npm and NuGet packages.
  - [`protect-main.sh`](../scripts/protect-main.sh) - Creates or checks the main branch ruleset for one maintainer. It requires passing CI and zero approvals.
- `docs/`
  - [`01-PRODUCT.md`](01-PRODUCT.md) - Defines user outcomes, requirements and acceptance scenarios.
  - [`02-ARCHITECTURE.md`](02-ARCHITECTURE.md) - Describes storage boundaries, consistency, recovery and failure modes. The roadmap supersedes its stack choices.
  - [`03-RESUME-ENGINE.md`](03-RESUME-ENGINE.md) - Specifies bindings, layouts, design tokens and rendering behavior.
  - [`04-INTEGRATIONS.md`](04-INTEGRATIONS.md) - Specifies matching, MCP, delivery and analytics contracts.
  - [`05-ROADMAP.md`](05-ROADMAP.md) - Orders implementation work and defines dependency and evidence requirements.
  - [`DEVELOPMENT.md`](DEVELOPMENT.md) - Covers local Aspire setup, standalone apps, database migrations, verification, CI and deployment.
  - `CODEMAP.md` - Connects tasks to implementation files, tests and this maintenance workflow.

## Skill files

| Purpose | Backend | Frontend |
|---|---|---|
| Select the right project and open its annotated Markdown guide | [SKILL.md](../.agents/skills/tailor-folio/SKILL.md) | [SKILL.md](../.agents/skills/tailor-folio-angular/SKILL.md) |
| Read language and testing rules | [C#](../.agents/skills/tailor-folio/references/csharp.md) | [TypeScript](../.agents/skills/tailor-folio-angular/references/typescript.md) |
| Check framework-specific requirements | [ASP.NET Core](../.agents/skills/tailor-folio/references/aspnet-core.md) | [Angular](../.agents/skills/tailor-folio-angular/references/angular.md) |
| Configure display name, prompt and activation | [openai.yaml](../.agents/skills/tailor-folio/agents/openai.yaml) | [openai.yaml](../.agents/skills/tailor-folio-angular/agents/openai.yaml) |
| Supply the skill picker icon | [icon.svg](../.agents/skills/tailor-folio/assets/icon.svg) | [icon.svg](../.agents/skills/tailor-folio-angular/assets/icon.svg) |

## Update a guide

The agent making a code change maintains the Markdown by hand in the same commit.

1. Read the changed files and open the owning project's guide from the corresponding skill. For a new project, create a Markdown page under `references/tree/` and link it from the skill's directory tree with a short summary.
2. Mirror the real folders with nested bullets. Link each filename to its source using a relative path. Explain the behavior, key symbol or test assertion that would help another agent decide to open the file. See the [persistence guide](../.agents/skills/tailor-folio/references/tree/src/TailorFolio.Persistence.md) and [heading guide](../.agents/skills/tailor-folio-angular/references/tree/projects/resume-components.md) for examples.
3. Revise descriptions whenever behavior changes. Move entries and fix links for renames. Remove entries for deleted files. Update project summaries in `SKILL.md` and the task links on this page when responsibilities move.
4. Before committing, compare the guides with the actual changes and follow the affected links. Include tracked tests, migrations and lockfiles. Exclude build output, caches, credentials and personal data.

### Account access

Follow the [account API](DEVELOPMENT.md#account-api) through the [API guide](../.agents/skills/tailor-folio/references/tree/src/TailorFolio.Api.md) and [Identity store](../.agents/skills/tailor-folio/references/tree/src/TailorFolio.Persistence.md). The [bootstrap operation](../deploy/bootstrap-admin.sql) provisions the first verified admin under the same role table lock as API writes.
