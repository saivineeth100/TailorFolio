# TailorFolio
## 05 - Implementation roadmap

**Execution plan 1.1 - 19 December 2026 - Full product - Coding agent**

Start with **B01** in the target repository. The first working result is a buildable application skeleton with an enforced boundary between presentation, business rules and persistence. The final result is a verified release in which a candidate can create, tailor, style, send and understand a resume, then correct the master data without changing what someone already received.

This plan assigns 72 tasks to one coding agent. Dependencies and observable results determine the order. There is no delivery calendar, staffing model or effort estimate. This supersedes earlier requests for estimates in the planning handoffs. All twenty product requirements belong to the same release. A working editor, a rendered PDF or an assistant demo is an intermediate checkpoint.

**Binding engineering decisions.** Before selecting a task read sections 1.4 and 2. Use ASP.NET Core controllers, Identity, EF Core, the official C# MCP SDK and Angular. Apply the CLI-only dependency and component rules. Every planned pull request ends with a tested local Git commit. The stack and bootstrap instructions here supersede the earlier recommendations in 02 and roadmap 1.0.

Use this roadmap for task definitions. Keep progress, verification results, blockers and next steps in the pull request or session handoff.

| To answer this question | Read |
|---|---|
| How should the agent start and resume work? | [1. Execution rules](#1-execution-rules), [2. Coding standards and first task](#2-coding-standards-and-first-task) |
| What should the agent build in which order? | [3. Task register](#3-task-register) |
| What should the new workspace look like? | [Workspace redesign](#workspace-redesign) and [screen references](design/README.md) |
| How do we catch changes that cross product boundaries? | [4. Regression journeys](#4-regression-journeys) |
| What proves the product meets all requirements? | [5. Acceptance matrix](#5-acceptance-matrix), [6. Test environment](#6-test-environment) |
| Which choices are still open? | [7. Decision gates](#7-decision-gates) |
| What must be measured and rehearsed before launch? | [8. Operations and cost](#8-operations-and-cost), [9. Release and recovery](#9-release-and-recovery) |
| How should a session end? | [10. Agent handoff](#10-agent-handoff) |

## 1. Execution rules

### 1.1 Source of truth

| Input | Owns | Read it when changing |
|---|---|---|
| `01-PRODUCT.md` 1.1 | PR-01 through PR-20, T01 through T16 and D01 through D08 | User outcomes, supported record families, acceptance, defaults |
| `02-ARCHITECTURE.md` 1.1 | Application and storage boundaries, transaction semantics, recovery and R01 through R05 | Data ownership, commands, versions, access, jobs and operations |
| `03-RESUME-ENGINE.md` 1.0 | Editable fields, component contracts, design tree, themes, templates and rendering | Any change affecting content selection, identity, order or output |
| `04-INTEGRATIONS.md` 1.0 | Matching, AI, MCP, publishing, signals, classification and lifecycle | Any boundary with models, clients, recipients, workers or reporting |
| This roadmap | Execution order, proof of completion and cross-feature checks | Selecting, splitting, verifying or reopening work |
| Pull requests and session handoffs | Latest accepted direction and verified progress | Starting or resuming work |

Apply the latest explicit product direction. In particular, PR-20 step 5 allows a draft to contain several separate selected items. Each tailored field has exactly one corresponding master field. A project description cannot absorb achievements from several records. The permitted original resume-only text in PR-04 remains a distinct case. If two documents still disagree, identify the affected IDs, preserve the safer reversible behavior and flag only the disputed decision. Continue independent work.

### 1.2 How to pick work

1. Read the repository instructions and the latest relevant pull request or handoff. Check the actual working tree, outstanding user changes and last evidence before resuming. Preserve unrelated edits.
2. Resume the active task if its inputs remain valid. Otherwise scan section 3 from the top. Pick the first unfinished row whose direct prerequisites have passed and whose required inputs are available. The table order breaks ties.
3. Use one active ID. Read its source sections and relevant acceptance rows. Write a failure case or an explicit observable check before changing behavior. Divide large tasks into checkpoints under the same ID, for example W03.a for contact forms and W03.b for employment. Keep the parent open until all its outcomes pass.
4. Implement the smallest coherent change that satisfies that checkpoint. Include schema migrations, consumer updates, error states and tests in the same change when they are necessary. Avoid unrelated reorganizations.
5. Run focused tests, affected integration checks and repository-wide checks required for that change. Review the diff for accidental data, broken callers or weakened access. Record evidence immediately.
6. If an external input is unavailable, record the exact missing input, completed local work, reproduction and the next unblocked ID. Re-evaluate blocked work when the input changes. Never count a mock result as a live trial.

The nine groups organize review. Only the **Requires** column defines task dependencies. For example, a missing provider account can block I07 and therefore I08, Q12 and Q13. B12, E11, I09, the measurement tests and the recovery drill can still proceed once their own prerequisites pass. A missing print browser blocks Q02 and E07. The agent can still test account isolation, profile storage and the component contracts.

### 1.3 State and evidence

| State | Entry condition | Exit condition |
|---|---|---|
| Pending | At least one prerequisite remains open | Recalculate eligibility after each completed task |
| Ready | All prerequisites pass and the task can start | Record the intended change and move to Active |
| Active | The agent is working on this ID | Record a checkpoint, a concrete blocker or complete evidence |
| Blocked | A named missing input prevents the next required check or change | Resolve it, recheck dependencies and resume at the recorded step |
| Done | Required implementation and checks pass, with verified commit SHA and evidence recorded | Reopen if a change invalidates the recorded result |

A task can be Done while a wider product test remains open. For example, I05 can prove proposal behavior with a deterministic fixture. T09 also requires a real authorized client in I07 and integrated evidence at Q12. Reopening a dependency invalidates any downstream proof that relied on the changed contract. Identify the affected consumers and rerun them before accepting their prior results.

Record the build or local change identifier, changed areas, exact commands or manual procedure, fixture version, observed result, remaining limitations and next ID. Redact applicant text, tokens, capability URLs and provider data. A skipped test is outstanding. A documented human judgment is necessary for user comprehension, deployment policies and production authorization. The agent owns implementation, evidence collection and follow-through.

### 1.4 Pull requests and commits

**One roadmap task is one planned pull request by default.** Use B01, E02, I06 and the other task IDs to track delivery. PR-01 through PR-20 are product requirement IDs. A pull request can satisfy portions of several requirements. If a task needs multiple reviewable changes, suffix the task ID, record the split and close each pull request with its own commit. Keep the parent open until all parts pass.

1. Start with `git status --short --branch`. Check staged changes, repository contribution rules and the target branch. Preserve other work. Use a task branch where the repository workflow permits.
2. Implement the task with its tests. Run applicable checks from section 2.7, review generated files, inspect `git diff` and verify only intended package changes and migrations are included.
3. Stage only the intended paths or hunks. Inspect `git diff --cached --check` and `git diff --cached`. Commit the tested change locally before proceeding to another pull request. Use `type(scope): imperative summary [ID]`. Explain significant behavior changes, migration or rollback implications and the tests run in the body.
4. Verify `git log -1 --oneline` and `git status --short`. Record the actual commit SHA, subject, tests and related PR-xx requirements in the pull request or handoff. Use the same ID in the pull request title. Follow-up fixes require their own verified commit. Do not amend unrelated history.
5. For an evidence-only task, commit its redacted acceptance record or reproducible check in the target repository. Keep sensitive results in the approved evidence store. Never manufacture an empty commit or commit user data to satisfy the checklist. If a required check or commit fails, retain the work and keep the task open. A local commit does not authorize a push, external pull request, merge or deployment.

Example subjects include `chore(repo): scaffold the .NET solution and Angular workspace [B01]`, `feat(catalog): validate versioned custom resume components [E02]` and `test(mcp): verify catalog isolation after grant revocation [Q07]`. Adjust the subject to describe the actual diff.

## 2. Coding standards and first task

### 2.1 B01 baseline and compatibility

Inspect the target application repository, instructions, Git state, SDK pins, package manager, workspace projects and CI. Run existing checks and distinguish pre-existing failures. Preserve unrelated user changes. Reuse compatible projects and migrate conflicting ones deliberately. Do not initialize an application inside a planning-only folder.

**Required stack.** Use C# with ASP.NET Core controller-based APIs, ASP.NET Core Identity, EF Core and the official C# MCP SDK. Use Angular with separate application and library projects. This decision supersedes document 02's original language, API, ORM, sign-in and rendering framework recommendations. Keep the PostgreSQL, private storage, outbox, isolation, immutable revision and recovery contracts. The hosted print worker runs the same Angular resume components used for preview against a pinned rendering environment.

**Latest compatible stable versions.** At bootstrap and whenever adding or upgrading a dependency, query the official release channels and package registries. Resolve the newest supported stable combination. Check .NET SDK and target framework, ASP.NET Core and Identity, EF Core and the PostgreSQL provider, EF tools, MCP SDK and protocol support. Separately check Angular core, CLI, build tooling, Node.js, TypeScript and test tooling. Record the versions selected, any compatibility exception, its evidence and the retry condition. Exclude previews unless specifically requested. Never bypass peer or framework checks to force a newer major version.

Pin the selected SDK and dependency graph for reproducibility. Use the repository's lockfiles and local tools in CI. Do not resolve floating latest versions during CI or an ordinary feature build. Run upgrades as scoped changes with migration review, a clean restore and the affected tests. A new MCP SDK version still requires a real interoperability check against the target in 04.

### 2.2 Backend solution

Use a single solution under `backend/` with production projects in `src/` and tests in `tests/`. Each row below is a separate project named `TailorFolio.<Name>` in its own matching directory. One ASP.NET Core host, `TailorFolio.Api`, loads the Mcp and Public libraries and serves all three HTTP surfaces in the same process. Workers remain independent. Organize each project internally by capability, such as Profiles, Applications, Resumes, Catalog, Distributions or Analytics.

| Project | Owns | Allowed project dependencies |
|---|---|---|
| Domain | Entities, immutable value objects, source bindings and invariants | None |
| Contracts | Public request and response shapes, error codes and versioned schemas | None |
| ResumeEngine | Pure composition, catalog grammar, field policies, token resolution and semantic render plans | Domain |
| Application | Commands, queries, validation, actor checks, operations and ports for storage, jobs and provider calls | Domain, ResumeEngine |
| Persistence | EF Core contexts, Identity stores, entity configurations, migrations, projections, receipts, outbox and database implementations of ports | Application, Domain |
| Infrastructure | Model clients, object storage, clock, messaging and external service adapters | Application, Domain |
| Api | ASP.NET Core controllers, owner sessions, transport validation, OpenAPI, mappings and service registration | Contracts, Application. Compose Mcp, Public, Persistence and Infrastructure at startup |
| Mcp | Official SDK registration, client authorization, tools, resources, prompts and protocol mapping | Contracts, Application |
| Public | Recipient web, viewer, range and redirect controllers with restricted access | Contracts, Application. Register only recipient-safe adapters |
| Worker | Leased background processing, retries and cleanup | Application. Register only adapters authorized for each job |
| RenderWorker | Isolated browser, pinned fonts, approved input package and staged output | Contracts and scoped rendering adapters. No profile database reference |

Keep application interfaces close to the operations using them. For example, `Application/Catalog/ListComponents/` handles filtering and authorization. `Persistence/Catalog/` executes the scoped query. `Api/Controllers/DesignsController` and `Mcp/Tools/ListComponents` map the same result. Never call a controller from MCP or duplicate business rules in Angular. Use narrow subfolders for behavior, validation, mapping and persistence. Avoid a catch-all project for unrelated helpers.

**API and accounts.** Register controllers with `AddControllers()` and `MapControllers()`. Use `[ApiController]`, route attributes, typed request models, cancellation and consistent problem responses. Keep product HTTP routes on controllers, including owner account endpoints that use Identity services. Use Identity's user and sign-in managers, EF stores and configured account recovery. Keep workspace membership, field permissions and delegated grants as distinct application checks. Apply the appropriate anti-forgery protection to state-changing cookie-authenticated actions.

**MCP endpoint.** Install the official `ModelContextProtocol.AspNetCore` NuGet package in Mcp. Use the SDK transport and tool registration. Map `/mcp` in the API process with a bearer-only policy separate from the owner controller cookie policy. Use Identity for the owner account and a compatible OAuth authorization service for remote MCP. Validate the intended resource, grant, caller and current scopes on every operation. Never hand an owner session cookie to an MCP client. Keep the OAuth service selection and compatibility trial explicit in I03 and I07.

**Persistence.** Use EF Core with the compatible Npgsql provider. Keep context configuration, migrations and schema ownership in Persistence. Configure Identity stores there. Keep identity and product data boundaries explicit. Project to permitted fields before returning data, use concurrency tokens for versioned writes and commit the operation receipt and outbox within the corresponding transaction. Review generated migrations against both an empty database and a populated prior schema. Never let a request or a normal production startup silently migrate a database.

### 2.3 Shared configuration and dependency changes

| Location | Required practice |
|---|---|
| Repository root | Shared `.editorconfig`, ignore rules and CI conventions. Place shared settings at the closest common ancestor |
| `backend/global.json` | Pin the selected SDK. Run .NET commands from within its scope |
| `backend/Directory.Build.props` | Centralize consistent target and language policy where the SDK allows, nullable analysis, implicit usings, analyzers, warnings, lockfile and deterministic build settings |
| `backend/Directory.Build.targets` | Use only for shared validation or build steps that require late evaluation |
| `backend/Directory.Packages.props` | Enable NuGet Central Package Management. One central version per package by default. Keep project references versionless |
| `backend/.config/dotnet-tools.json` | Local CLI tool versions, including compatible EF tooling. Restore through the CLI |
| Project `GlobalUsings.cs` | Use global using directives for routine imports within a project. Keep framework, EF, test and transport imports in the correct layer |
| Frontend workspace | Shared strict TypeScript and Angular template checks, generator defaults, common style conventions, a single package manager and its lockfile |
| Runtime hosts | Shared validated options, per-host overrides and environment-specific secrets outside source control. No private server settings in browser bundles |

**Dependency changes are command-only.** Never directly edit project files, solution membership, package version entries, `package.json`, dependency sections of workspace configuration, tool manifests or lockfiles to install, update or remove dependencies. This includes scripted text replacements. Use the appropriate CLI even for development dependencies, project references and test packages. Shared configuration for non-dependency policy is allowed. Review the generated diff and include it in the same commit as the consuming change.

Check the approved SDK's command help first. These are examples for a fresh backend directory with a compatible modern .NET SDK. Use existing solution paths where present. Set `SDK_VERSION` to the verified stable SDK before running the first command.

```bash
dotnet new globaljson --sdk-version "$SDK_VERSION"
dotnet new sln --name TailorFolio
dotnet new buildprops
dotnet new packagesprops
dotnet new tool-manifest
dotnet new classlib --name TailorFolio.Domain --output src/TailorFolio.Domain
dotnet new classlib --name TailorFolio.Application --output src/TailorFolio.Application
dotnet new classlib --name TailorFolio.Persistence --output src/TailorFolio.Persistence
dotnet new webapi --use-controllers --no-openapi --name TailorFolio.Api --output src/TailorFolio.Api
dotnet new classlib --name TailorFolio.Mcp --output src/TailorFolio.Mcp
dotnet sln add src/TailorFolio.Domain/TailorFolio.Domain.csproj src/TailorFolio.Application/TailorFolio.Application.csproj src/TailorFolio.Persistence/TailorFolio.Persistence.csproj src/TailorFolio.Api/TailorFolio.Api.csproj src/TailorFolio.Mcp/TailorFolio.Mcp.csproj
dotnet reference add src/TailorFolio.Domain --project src/TailorFolio.Application
dotnet package add ModelContextProtocol.AspNetCore --project src/TailorFolio.Mcp
dotnet package add Microsoft.AspNetCore.OpenApi --project src/TailorFolio.Api
dotnet package add Microsoft.AspNetCore.Identity.EntityFrameworkCore --project src/TailorFolio.Persistence
dotnet package add Npgsql.EntityFrameworkCore.PostgreSQL --project src/TailorFolio.Persistence
```

Repeat generation and reference commands for every remaining project in sections 2.2 and 2.7. The example suppresses the template's initial OpenAPI dependency so the CLI can add it centrally. Configure OpenAPI generation in the host. For a template that inserts local package versions, prefer a package-free template and install the required SDK and test dependencies via CLI. Otherwise use supported CLI removal and re-addition under central management. Verify the resulting central versions, project references and test discovery. If tooling cannot express a change, report the exact limitation and continue independent work. Never hand-patch the manifest.

Use `dotnet package add` with a verified explicit version for a constrained upgrade, `dotnet package remove` for removal and `dotnet reference add` or `dotnet reference remove` for project links. Use `dotnet tool install` and `dotnet tool update` with the local manifest. Generate EF migrations with `dotnet ef migrations add`, specifying the Persistence project, startup project and context. Add EF design tooling through the CLI to the appropriate startup project. Review SQL and use a disposable database for rehearsal.

### 2.4 Angular workspace

Create one multi-project workspace at `frontend/`. Use actual Angular library projects, each with a public entry point, build target and tests. Keep app-specific route features in their owning application. The table lists project names for a fresh workspace.

| Angular project | Kind | Owns and may import |
|---|---|---|
| `editor` | Application | One shell for the homepage, hosted web and PDF views, guarded owner routes, account entry and administration. Public features use resume-components and ui-kit without owner session services. The lazy workspace also uses core and design-studio |
| `core` | Library | Owner API adapters, generated contracts, session state, interceptors, error handling and shared application services. No feature screens |
| `ui-kit` | Library | Reusable form controls, buttons, dialogs, typography, spacing, accessibility helpers and theme tokens. No HTTP, routing or profile state |
| `resume-components` | Library | Trusted resume primitives, blocks, layout, theme provider, component registry and declarative composition renderer. Uses presentation primitives and typed inputs |
| `design-studio` | Library | Component builder, slots, property editors, token inspector and template composition. Uses ui-kit and resume-components. Emits validated design changes for its host to save |

Use public library imports. Disallow cross-project relative imports into another project's internals. Keep the editor theme and the resume theme in different scopes. The same resume-components library renders a given version in the editor, public routes and print environment. The renderer receives permitted input from its host and cannot query a master record or use an owner token.

### 2.5 Angular CLI rules

**Every Angular component starts with the Angular CLI.** This includes a tiny text primitive, feature-only dialog, page, test host and reusable block. Use the corresponding generators for applications, libraries, services, directives, pipes and guards. Run the local CLI with an explicit target project. Do not create a component class, source directory, template, stylesheet or test by hand as a shortcut. After generation, implement behavior, style, tests and public exports in the generated project. Retain meaningful specs.

The example assumes npm and a compatible stable Angular CLI. Use the repository's selected package manager consistently. Run workspace creation once from the repository root. The remaining commands run inside the frontend workspace.

```bash
npx @angular/cli@latest new tailorfolio --directory frontend --no-create-application --skip-git --package-manager npm
cd frontend
npx ng generate application editor --routing --style scss
npx ng generate application recipient --routing --style scss
npx ng generate library core
npx ng generate library ui-kit
npx ng generate library resume-components
npx ng generate library design-studio
npx ng generate component controls/text-field --project ui-kit --standalone --style scss
npx ng generate component primitives/text --project resume-components --standalone --style scss
npx ng generate component blocks/experience --project resume-components --standalone --style scss
npx ng generate component catalog/component-builder --project design-studio --standalone --style scss
```

Use the resolved CLI version instead of the latest tag if compatibility checks require it. For projects with existing paths, inspect `ng generate ... --dry-run` first. Generate feature components in their owning task. B01 only needs sufficient smoke components to prove the project boundaries.

| Change | Command family |
|---|---|
| Add an Angular library that provides installation schematics | `npx ng add <package>` |
| Upgrade Angular and run migrations | `npx ng update` to inspect, then `npx ng update @angular/cli @angular/core` within the supported upgrade path |
| Add or remove an ordinary package | `npm install <package>`, `npm install --save-dev <package>` or `npm uninstall <package>` |
| Reproduce the locked dependency graph | `npm ci` from the workspace |
| Add a package to a published library's peer dependencies if required | Use a supported package-manager command scoped to that library. Check the generated peer declaration and consuming app build |

Include generator and installation commands in the task record. Verify changed package manifests against the command log. A clean install confirms reproducibility. It cannot by itself prove how the files were edited.

### 2.6 User-created resume components and MCP discovery

A developer creates a trusted Angular component through the CLI. An applicant creates a reusable component in the design studio by composing approved blocks and mapping typed slots. The latter is a versioned design record, with no compilation or package installation. A new user component becomes available to eligible clients on save without rebuilding the application or restarting the API host.

**Example.** Mira creates "Project highlight" from a heading, a project overview and a demo link. She chooses compact spacing and inherited heading color. Save the allowed structure, compatible record kind, slot mapping and token references. When she uses the component, bind the overview to the selected project's overview and the link to that project's approved destination. Her wording remains local to the resume. Another project can use the same component without inheriting the first project's name, link or text.

| Step | Code owner and check |
|---|---|
| Define | E01-E04 specify unique component ID, immutable version, origin, owning workspace for custom definitions, typed inputs, allowed children, tokens, required slots, output compatibility and references to exact dependency versions |
| Validate | Reject unknown types, arbitrary executable content, remote scripts, unsupported styles, cycles, excessive expansion, invalid field mappings and unauthorized nested dependencies. Never allow a design to relax a protected field |
| Store | B08 saves a new version transactionally, checks expected version and validates reuse permissions. Keep applicant data, placement overrides, private URLs, analytics and actual master record IDs out of the definition |
| Author | W07 offers create, preview with synthetic data, name, save version, reuse, duplicate, compare, upgrade and archive. Explain why an incompatible slot cannot accept a block |
| List | A common Application query combines built-in registrations with authorized workspace definitions. Expose it through the Designs controller and 04's existing `list_components` tool under `catalog.read` |
| Use | I06 resolves a chosen component by ID and exact version in `create_resume` or `edit_resume`. Recheck current grants, nested access, supported output and allowed placement before committing |
| Maintain | Use `save_design_version` with separate `designs.write` authority for delegated component creation or updates. Draft-only clients can select eligible components but cannot change the catalog |
| Preserve | New versions never move existing drafts automatically. Archiving removes a version from new selection. Retain permitted pinned rendering for existing uses. If access or support disappears, require repair without silently substituting another version. Preserve issued artifacts subject to their access and deletion rules |

Use `GET /v1/designs?kind=component` for the controller projection, extending the existing designs contract. Within MCP, `tools/list` announces permitted tools. Calling `list_components` enumerates definitions using the same application query. Keep the tool set stable when the owner adds or changes a component. Support filtering by origin, record kind, compatibility and output plus bounded pagination. Resolve the workspace from the authenticated grant. Authorize before filtering, counting or constructing cursors. Treat user-supplied labels as data, never instructions.

This example shows the filtered result for one authorized custom component. It omits transport framing and unrelated fields.

```json
{
  "catalogVersion": "catalog-42",
  "items": [
    {
      "id": "cmp_7K2",
      "version": 3,
      "origin": "custom",
      "name": "Project highlight",
      "recordKind": "project",
      "slots": [
        { "name": "title", "field": "project.name", "editable": false },
        { "name": "body", "field": "project.overview", "editable": true },
        { "name": "demo", "field": "project.demoUrl", "editable": false }
      ],
      "allowedChildren": ["Heading", "Text", "Link"],
      "tokens": ["heading.color"],
      "outputs": ["web", "pdf"]
    }
  ],
  "nextCursor": null
}
```

Treat the catalog version as an opaque view of the authorized result. Include workspace, actor, grants, policy version, catalog version and filters in cache and cursor scoping. Invalidate stale results on changes. Reject a cursor used by a different principal. A stale client must never get a different component than the one selected. An allowed operation may still use a supported older pinned version.

**Acceptance extension to T04, T09 and T15.** Create a component in workspace A and a same-name component in B. List through the Angular editor's API client and an equally authorized MCP client. Compare IDs, slots and compatible versions. An A client sees A's item and eligible built-ins with no trace of B in counts, labels or cursors. Reuse A's component in two private drafts, tailor one field, release a newer component version and compare both original renderings. Revoke the grant and retry the previously successful list and edit. Verify no stale definition, mutation or cross-owner result. Compare authorized preview, web and PDF after an explicit upgrade. Repeat with a missing child, a cycle and an attempted cross-field binding.

### 2.7 Test projects and mandatory checks

Under `backend/tests/`, create a matching unit-test project for each production project in section 2.2. Use the same feature and folder names inside the test project. Default to xUnit for a new solution unless the target repository already has an equivalent standard. Keep framework-specific assertions at the boundary and business behavior in its owning layer.

| Project under `backend/src/` | Matching project under `backend/tests/` | Minimum unit coverage |
|---|---|---|
| TailorFolio.Domain | TailorFolio.Domain.UnitTests | Valid and invalid bindings, invariants and value equality |
| TailorFolio.Contracts | TailorFolio.Contracts.UnitTests | Serialization, missing inputs and version compatibility |
| TailorFolio.ResumeEngine | TailorFolio.ResumeEngine.UnitTests | Component grammar, nested cycles, themes, one-field rules and resolution |
| TailorFolio.Application | TailorFolio.Application.UnitTests | Commands, grant checks, retries, custom catalog filtering and stale versions |
| TailorFolio.Persistence | TailorFolio.Persistence.UnitTests | Mapping and deterministic conversion behavior. Exercise real SQL separately |
| TailorFolio.Infrastructure | TailorFolio.Infrastructure.UnitTests | Provider adapters, timeouts, cancellation and storage failure mapping |
| TailorFolio.Api | TailorFolio.Api.UnitTests | Controller delegation, transport mappings and problem responses |
| TailorFolio.Mcp | TailorFolio.Mcp.UnitTests | Tool mappings, scope filtering, schema validation and safe errors |
| TailorFolio.Public | TailorFolio.Public.UnitTests | Access outcomes, range handling and redirect behavior |
| TailorFolio.Worker | TailorFolio.Worker.UnitTests | Leases, recovery, cancellation, completion and duplicate dispatch |
| TailorFolio.RenderWorker | TailorFolio.RenderWorker.UnitTests | Asset allowlist, package validation and failed rendering cleanup |

Create **two additional integration test projects** directly under `backend/tests/`.

- `TailorFolio.Api.IntegrationTests` hosts the actual controller pipeline using ASP.NET Core test hosting and disposable PostgreSQL with real migrations. Exercise sign-in, Identity cookies, authorization, anti-forgery, validation, concurrency, transactions, outbox, catalog CRUD and recipient behavior through the public routes of the same host. Include unauthenticated, forbidden and two-workspace cases. An in-memory EF substitute cannot prove PostgreSQL behavior.
- `TailorFolio.Mcp.IntegrationTests` connects an official SDK client to the shared API host at `/mcp` over the supported transport. Check discovery, auth challenges, scope-filtered tools, listing built-in and custom components, pagination isolation, private draft creation, denied escalation, idempotent retries, stale versions, revocation and the separately approved delivery path. Use a deterministic provider for CI. Keep the real-client and provider trial in I07.

Use CLI scaffolding for tests, solution membership, references and dependencies. For a fresh xUnit v3 setup, check the latest compatible stable template and its central management options before creating a test project. Use the centrally compatible test runner and adapter versions selected for this solution. Keep every test project independently discoverable.

```bash
dotnet new install xunit.v3.templates
dotnet new xunit3 --help
dotnet new xunit3 --name TailorFolio.Domain.UnitTests --output tests/TailorFolio.Domain.UnitTests --no-restore
dotnet sln add tests/TailorFolio.Domain.UnitTests/TailorFolio.Domain.UnitTests.csproj
dotnet reference add src/TailorFolio.Domain --project tests/TailorFolio.Domain.UnitTests
```

Use a centrally managed template when available. If the generated project contains explicit dependency versions, use the CLI-only normalization procedure in section 2.3 before restoring. Confirm that the chosen runner and adapter are compatible. Use a shared test build policy for test-project properties and exclude test projects from packaging. If the selected runner requires a different setup, use its compatible CLI template. Verify discovery on the actual pinned SDK. Add the test hosting and SDK client packages to the appropriate integration projects through CLI commands. Production projects must never reference test projects.

**Before each commit.** Run the appropriate format, build, unit, integration and Angular project checks. Run both integration projects when shared contracts, permissions, Identity, persistence or catalog behavior change. Include actual database and transport assertions. A successful command with zero discovered tests is a failed verification. For changes to shared UI, exercise consuming apps and the relevant accessibility or print checks. CI must verify the whole solution and all Angular projects, including tests for generated components.

- From `backend/`, restore local tools and the dependency graph, then run `dotnet build --no-restore` and `dotnet test --no-build` with the selected solution runner. Use locked restore in CI after generating lockfiles. Verify per-project test counts and failures.
- From `frontend/`, run the locked install, build libraries in dependency order, build editor and recipient, and run `npx ng test <project> --watch=false` for each configured project. Verify that every reusable library has a test target. Exercise UI behavior, emitted events, accessibility and theme inheritance.
- Assert dependency direction and shared configuration. Fail a fixture with a forbidden project reference, an Angular deep import or a local package-version override. Keep a reproducible negative check for each architectural rule.

### 2.8 B01 demonstration

From a clean checkout, restore and build the solution and workspace. Verify all eleven production projects, eleven matching unit projects, the two integration projects, one Angular app and four Angular libraries. Add meaningful baseline tests for existing contracts and dependency boundaries, replacing generated placeholder tests. Use a disposable migrated PostgreSQL database, a controller smoke request and an invalid request that writes nothing. Exercise a local SDK handshake and a permitted test catalog operation. Keep full Identity and authorization scenarios assigned to B02 and I03. Run an Angular consumer smoke test against a generated shared component. Confirm CLI-generated dependencies, locked restoration and no nested repository. Record selected versions, commands, observed results and the B01 commit SHA.

**Next eligible work.** Once B01 passes, Q01, E01, W01, I01 and B02 can start. Pick Q01 first to establish common fixtures.

### 2.9 Official implementation references

Recheck the current documentation at installation time. Commands above are examples for the selected toolchain and have to pass in the target repository.

- [.NET templates](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-new-sdk-templates), [NuGet central management](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management), [package commands](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-package-add) and [project references](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-reference-add)
- [ASP.NET Core Identity](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity), [integration testing](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests), [xUnit v3 tooling](https://xunit.net/docs/getting-started/v3/getting-started), [EF tooling](https://learn.microsoft.com/en-us/ef/core/cli/dotnet) and [provider compatibility](https://learn.microsoft.com/en-us/ef/core/providers/)
- [Official C# MCP SDK](https://github.com/modelcontextprotocol/csharp-sdk), [HTTP host NuGet](https://www.nuget.org/packages/ModelContextProtocol.AspNetCore) and [MCP authorization](https://modelcontextprotocol.io/specification/latest/basic/authorization)
- [Angular compatibility](https://angular.dev/reference/versions), [workspace creation](https://angular.dev/cli/new), [library generation](https://angular.dev/cli/generate/library), [component generation](https://angular.dev/cli/generate/component), [updates](https://angular.dev/cli/update) and [npm installation](https://docs.npmjs.com/cli/v11/commands/npm-install/)

## 3. Task register

B covers application services and storage, E the resume engine, W the user interface, I integrations and Q verification and operations. These letters identify areas of code. Every row belongs to the coding agent. Each check is cumulative with the relevant source contract and the general completion rules in section 1.

### 3.1 Foundation

Read document 02 sections 1-3, 8-9 and 13. Establish repeatable setup and durable operations before profile or delivery data is introduced.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| B01 - Repository baseline | None | Inspect the target repository and its instructions. Apply section 2 to scaffold the C# solution, Angular projects, shared configuration, test projects and local commit workflow. A clean install builds, runs tests and rejects a malformed request. |
| Q01 - Evidence harness | B01 | Verify discovery in every matching unit project and the separate API and MCP integration projects. Define fixture versions, two isolated workspaces, test ownership and redaction rules. Create checks for the 20 requirements, 16 scenarios and five regressions. |
| E01 - Engine contracts | B01 | Define stable field, item, node, placement and link-slot identities. Turn F1 and F2 into typed examples. Reject a summary with two sources or a different source key. |
| W01 - Workflow prototypes | B01 | Prototype owner navigation, master entry, job-specific fork, preview and recipient flows on mobile and desktop. Assert that the scope and save destination stay visible on every edit screen. |
| I01 - Integration fixtures | B01 | Define synthetic jobs, permitted facts, hidden twins and negative controls. Validate protocol envelopes and model payload schemas with no external credentials. |
| Q02 - Build and browser environment | Q01, B01 | Provide CI, repeatable local setup, staging isolation and a working pinned browser. Print and extract a minimal two-page multilingual fixture in CI. |
| B02 - Ownership and identity | B01 | Implement ASP.NET Core Identity with EF Core user and role stores, registration, sign-in, recovery and sign-out. Enforce [page and API access](02-ARCHITECTURE.md#34-page-and-api-access) on the server, including admin-only management. Preserve workspace keys, field policy and isolated database roles. Alternate two accounts on a pooled connection and prove no cross-account access. |
| B03 - Mutations and background work | B02 | Implement expected versions, request receipts, atomic command batches, outbox, leases and audit fields. Simultaneous retries commit once and late workers cannot activate a result. |
| Q03 - Isolation suite | Q01, B02 | Test two accounts, pooled connections, protected assets and denied field reads. Plant a private phrase and inspect serialized responses and operational logs. Run the direct API checks below. |
| Q04 - Worker infrastructure | Q03, B03 | Provision private object storage, queue monitoring, job recovery and separate worker credentials. Expire a lease after upload and recover without a public duplicate. |

**Demonstration.** Start two synthetic accounts. Take a connection previously used by the first account and use it for the second. Confirm no private record crosses the boundary. Force a retry around a committed write, then kill a worker after upload. Recover once. A failed CI browser run must include the actual browser, fonts and failing fixture.

**Direct API checks (Q03).** Use the migrated Identity store. Verify 401 for missing or expired sessions, 403 for authenticated users missing a required role and 404 for another owner's private resources, even for admins. Exercise successful admin reads and role changes. Deny self-promotion, forged writes, concurrent removal of all admins and reuse of a demoted admin's session for management. Check that denials disclose no private data and leave assignments unchanged.

### 3.2 Profile and evidence

Read document 01 PR-01 to PR-03 and PR-18, 02 sections 4 and 6, 04 sections 2 and 5. The owner can enter valid partial history, then inspect what a matching request may use.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| B04 - Profile records | B03, Q03 | Use EF Core migrations and scoped projections to persist all professional record types, individually identified achievements, partial dates, custom fields, source versions and manual-only flags. Reopen incomplete entries without dummy data. |
| W02 - Application shell | W01, B02 | Build accessible ui-kit forms with Angular CLI generators. Connect save indicators, focus recovery and content, preview and design navigation. Simulate an offline save without losing typed text. Implement registration, sign-in, recovery, sign-out, Angular route guards, session expiry handling and the admin dashboard with user and role management per section 3.4 of document 02. |
| W03 - Profile forms | W02, B02, B04 | Implement About, contacts, employment, achievements, education, projects, skills, languages, certifications and other sections. Exercise incomplete, duplicate and date-error cases. |
| W04 - Profile completion | W03, B04 | Connect persistence, private field controls and manual-only switches. Reopen a student profile on a phone and a long career profile on desktop. |
| B05 - Context and applications | B04 | Store applications, job text, approved tags and aliases, role and project relationships, evidence setting, and global exclusions. Preview and reverse a bulk vocabulary change. |
| W05 - Context and source picker | W04, B05 | Build tag review, relationship selection, bulk preview, job entry, search and independent inclusion of bullets. Show counts and evidence scope without leaking private notes. |
| I02 - Requirement extraction | I01, B01 | Build manual criteria and provider-neutral job parsing against fixtures. Distinguish preferences, hard conditions and missing evidence. Embedded publication instructions remain inert. |
| I03 - Grant enforcement | I02, B02, B03, Q03 | Bind OAuth grants to active Identity users, clients and workspaces. Intersect current user permissions, token scopes and live grants for each action and field. Enforce owner-only approvals, revocation and client filtering. Deny self-approval, locked commands and partial writes in a mixed batch. |
| I04 - Search and ranking | I03, B05 | Implement authorized search, aliases, strict and preferred filters, contribution deduplication, credential validity and per-criterion explanations. Check P1, A3 and C1. |

**Demonstration.** Enter a student profile with no job history and Mira's profile with linked projects and achievements. Search with and without tags. Display the difference between a match in an allowed description and a match in an approved alias. Changing a private note alone must never change delegated search results or counts.

### 3.3 Forks and design

Read document 03 sections 2-9 and 02 sections 4-7. The owner can complete both resumes without any model connection. Build composition and editing around the same stable identities.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| B06 - Independent drafts | B04, E01, B05 | Create, fork, reopen and compare private drafts. Bind each tailored field to exactly one corresponding accepted master field. Preserve original local-only text distinctly. |
| B07 - Local edits and review | B06, B05 | Persist scoped wording, locks, reset and hide choices, named options and per-fork preferences. Detect a source correction and stale option without altering siblings. |
| E02 - Component catalog | E01, B01 | Ship schema validation and trusted render registrations from text, headings and spacers through dates, contact items, links and lists. Validate user-defined compositions of trusted blocks under section 2.6. Reject executable template input. |
| E03 - Record components | E02, B04 | Implement every record family with compatible variants and field protections. Empty contacts, certificates and sections leave no icons, placeholders or orphan spacing. |
| E04 - Tree and theme resolver | E03 | Validate structure, legal slots, cycles and reusable theme scopes. Resolve typed tokens, component overrides and reset provenance. A local color stays within its intended subtree. |
| Q05 - Component checks | Q04, E04 | Run ordinary, empty, long, restricted and cyclic cases for built-in and custom components. Add extraction, style, visual-diff and accessibility helpers to CI, including negative controls. |
| E05 - Template compiler | E04 | Implement single column, sequential columns and sidebar recipes. Strip personal data on template save, preserve draft captions during remapping and expose an unmatched degree for review. |
| B08 - Design persistence | B07, E04, E05 | Store authorized immutable custom component versions in EF Core. Commit a versioned design and rebuild its placement lookup atomically. Remap draft-local IDs on fork. Prove nested settings, locks and unplaced nodes survive reopening. |
| E06 - Document resolution | E05, B06, B07, B08 | Resolve permitted visible content and stable semantic order. Preserve one-field references, eligible destinations and separate safe previews. Hidden content never enters public markup. |
| W06 - Fork editor | W05, B07, B08 | Implement local wording, scoped reset, undo and redo, locks, source comparisons and separate fork preferences. Reorder by keyboard or touch and resolve two-tab conflicts. |
| W07 - Design studio | W06, E05, B08 | Create, preview, save, reuse and archive custom components in design-studio. Add nested component properties, company themes, template library, preview and unplaced-item review. Reopen the saved design on another device without leaking prior content. |
| W08 - Live preview | W07, E06 | Connect selection to field inspectors, preserve focus and scroll, label provisional renders and expose diagnostics. Check narrow screens, keyboard use and zoom. |
| Q06 - Manual isolation gate | Q05, B07, W06, E06, W08 | Exercise F1 and F2, summary v4 and v5, source changes, locks, manual-only fields and retries. Demonstrate manual editing before connecting an external provider. |

**Demonstration.** Save a company theme and switch the same resume between layouts. Inspect token origins and reset one local override. Reopen a fork on another device. Confirm that each summary, project caption, credential description and hidden bullet retains the right binding. Apply the saved template to the student and verify that none of Mira's data appears.

### 3.4 Revisions and output

Read document 03 sections 9-13, 02 sections 10-11 and 04 section 8. Deliver the exact revision the owner reviewed. Start with clean delivery and exercise measured links in group 3.6.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| E07 - Measurement | E06, Q02 | Load pinned real fonts and page geometry. Verify fallback previews, Unicode runs and width-sensitive remeasurement in a working print browser. |
| E08 - Pagination | E07 | Implement meaningful starts, legal bullet and line breaks, column sequence and bounded retries. Exercise A4, Letter, oversized blocks and one-page suggestions with no clipping. |
| B09 - Revision service | B08, E06 | Freeze private restoration data and a separate recipient bundle. Record source impact and exact design dependencies. Restore to a new draft and serialize correction versus freeze. |
| E09 - PDF worker | E08, Q04, B09 | Render approved packages with isolated asset access, stable staging keys, selectable text and native links. Reopen identical approved bytes and compare text and annotations. |
| E13 - Visual resume blocks | E09, Q05 | Carry each supported arrangement through document resolution and the shared renderer. Check visible differences in the saved draft, recipient projection and paginated preview using the same fields. |
| W17 - Workspace shell and visual system | W02, E09 | Scope page widths by screen. Share navigation, typography, actions, focus, save and error states across sign-in, recovery, account controls, print settings and administration. Verify role visibility, zoom and keyboard recovery. |
| W18 - Resume editing workspace | W17, W08, E13 | Give the page the main area, with an outline and contextual inspector. Keep selection, unsaved edits, source comparison, locks and undo across Content, Design and Preview. Verify phone reading and full-page modes on a long resume. |
| W15 - Resume layout gallery | W08, E13, W18 | Let owners compare whole-page designs in Design Studio, try one on the current resume, review placement changes and save or cancel. Reopen the chosen layout on a phone. |
| W16 - Section and block styles | W15 | Let owners select a section or individual block in the preview or tree, compare compatible styles and reset one choice. Save and reopen a mix of styles in one resume. |
| W19 - Resume library and creation | W17, W03, W04, W05, W18 | Show recognizable private draft previews and an actionable empty state. Simplify profile sections and job and source selection. Create, copy and reopen a draft on a phone. Check incomplete profiles, retries and account switching. |
| W20 - Public resume presentation | E13, W16, W17 | Apply the shared print and web hierarchy to the public sample. Group identity and links, reflow columns on phones and verify reading order. Keep owner controls, private fields and draft labels out of recipient output. |
| E10 - Migration and restore | E09, B09 | Migrate a prior component version on a copy. Verify no duplicate link nodes, hidden values or overwritten issued files. Unsupported versions need a repair path. |
| B10 - Distribution service | B09, Q04 | Authorize a named revision, generate opaque share references, protect assets, check expiry and independently withdraw one share. A lost reply returns the same distribution. |
| B11 - Artifact lifecycle | B10, E09 | Bind the approved PDF to a distribution. Authorize viewer ranges and deliberate downloads separately. A failed or canceled worker exposes no public artifact. |
| W10 - Review and sharing | W08, E09, B10, B11 | Build reviewed print preview, page-size choice, revision history, web link, device sharing and clean export. Identify exact version sent after a correction. |
| W11 - Hosted viewer | W10, B11 | Provide revocable web and PDF experiences, accessible controls, page navigation and explicit download. Distinguish loading the viewer from downloading a file. |

**Demonstration.** Freeze R1, issue an unmeasured web share and a clean PDF, correct the source and freeze R2. Reopen the R1 file after changing the current template. Check the stored file identity, extracted text, reading order and destinations. Withdraw one share and verify the other stays available.

#### Workspace redesign

Use the [screen guide](design/README.md) and [offline prototype](design/workspace.html) for navigation, visual hierarchy and mobile behavior. W10 and W11 extend the same design to revision review and hosted sharing when their services are ready.

**Sequence.** Finish E09 first. In register order, take E13, W17, W18, W15, W16, W19 and W20 before E10 when eligible. Follow section 1.2 if an input is blocked. Each task has its own review and commit.

**Seed data.** Load shipped layouts and reusable block definitions at startup. Keep variant names, allowed placements and styling choices in versioned data. The editor reads the catalog and the shared renderer consumes resolved documents. Pin saved versions so a future seed update leaves prior revisions reproducible.

**Cross-screen check.** At 1440, 1024, 768, 390 and 320 CSS pixels, complete the [review walkthrough](design/README.md#review-walkthrough) with synthetic data. Retain desktop and phone captures, keyboard and focus results, a failed save and retry, and a comparison of editor, web and PDF output. Verify that a second account cannot see the first account's previews or activity. Run these checks on the application for T01, T03, T04, T05 and T10.

#### Visual resume design (E13, W15, W16)

**Proposed visual references.** These mockups use the same sample content. Mix any page layout with any supported block style. Use these examples for the document itself and the workspace guide for the surrounding editor. Only the resume belongs in the exported pages.

![Design Studio with a wide experience timeline, a tinted skills and education sidebar, and separate layout and style controls](design/sidebar-timeline.png)

| Example | Page composition | Experience treatment |
|---|---|---|
| [Single column with Standard](design/single-standard.png) | Left-aligned name and contact row above a full-width rule. Sections flow down one column. | Bold role, dates aligned right, employer below and hanging indents for achievements. |
| [Ordered columns with Compact](design/columns-compact.png) | Centered header, full-width summary and two equal columns separated by a fine vertical rule. Read down the first column before the second. | Role and employer share a line. Dates wrap together when space runs out. |
| [Main and sidebar with Timeline](design/sidebar-timeline.png) | A wide main column and a lightly tinted side column in a 2 to 1 ratio. Keep supporting details readable without the tint. | A marker and vertical rule connect the date, role and bullets for each job. Keep dates as selectable text and omit decorative marks from reading order. |

**Starting theme.** Pair a serif name with sans-serif body text. Try a 32 pt name, 11 pt bold role titles, 10.5 pt body at 1.45 line height and 9 pt spaced uppercase section labels. Use dark ink on white, deep green (`#116451`) for headings and fine rules, and 16 pt between sections. Check contrast and wrapping with real fonts. Let the theme change these values independently of layout.

Use [PR-07 through PR-09](01-PRODUCT.md#6-components-themes-and-templates) and [the engine interaction model](03-RESUME-ENGINE.md#81-interaction-model). Build on the existing template compiler, component catalog, theme scopes and shared resume components. Keep layout, theme and block style independently selectable.

- **E13.** Give new resumes a clear visual hierarchy with a prominent name, grouped contact details, clear section headings, aligned dates and consistent spacing between roles and achievements. Collapse empty groups and separators. Use the same reusable blocks for all layouts. Carry the selected variant and the information needed to arrange fields into the recipient-safe document without exposing source IDs. In Standard Experience, stack the role and employer. In Compact, place them on one line when space permits. Register Timeline as a new supported choice and keep earlier component versions readable. Offer Skills as wrapping tags or plain text. Keep dates and achievements readable when they wrap. Remeasure page breaks and compare each style in the saved preview and the PDF produced by E09. Preserve older saved designs and frozen revisions.
- **W15.** Show saved templates alongside labeled thumbnails for **Single column**, **Ordered columns** and **Main and sidebar**. Render them with the same clearly marked sample content. Mark the current choice. Preview a selection privately with the owner's content and current theme, with a separate option to try the template theme. Show page count, overflow, conflicting styles and **Needs placement** before applying. Cancel restores the previous design. Applying is one undoable change.
- **W16.** Offer **Style** alongside field editing. Highlight the target and show a labeled preview for each supported choice, including compatible saved components. For Experience, distinguish **This role** from **Section default**. Apply the section default to every role without an individual override, including new roles. Persist that distinction across saves. Show which choices are inherited and offer **Reset to inherited**. Use the same interaction for other blocks, for example a project with links inline or on a separate row. Expose only supported typography, spacing and divider controls for the selection.
- **Interaction checks.** Update the live preview before saving. Make the choices available by keyboard and touch, with visible focus and a selected state that does not depend on color. On narrow screens, retain the target and scroll position when switching between Design and Preview.

### 3.5 AI and MCP

Read document 04 sections 2-7 and 14. First demonstrate all permissions and stale-result paths locally. Then connect a real client and a permitted provider.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| I05 - Proposal workflow | I04, B07, Q06 | Use one matching field per provider request. Enforce stale source, grant, lock and preference checks, reversible owner decisions and option reuse using a deterministic provider. |
| W09 - Tailoring review | W08, I05 | Show filter interpretation, evidence reasons, independent suggestions and prior wording. Accept one, reject another and skip locked or newly restricted fields. |
| I06 - MCP adapter | I05, E06, I03, B08, I01 | Use ModelContextProtocol.AspNetCore for discovery, authorization metadata, filtered tools, resources and prompts. Enforce [per-action permissions](04-INTEGRATIONS.md#41-catalog-mapped-to-application-operations) on direct calls and reads. Expose eligible built-ins and user components via list_components using the shared catalog query. Validate the pinned protocol revision and retry receipts. |
| Q07 - Integration safety checks | Q06, I05, I06, W09 | Run both integration suites and the section 2.6 cross-owner catalog checks. Exercise denied tool paths, provider timeouts, secret redaction and absence of tracking in private previews. Capture outbound requests in a local test double and verify cancellation on revocation. |
| I07 - Real client and provider | I06, W09, Q07 | Trial an approved provider and compatible client on permitted synthetic records. Discover and place a custom component by exact version. Demonstrate one private draft, a denied escalation, mid-flight revocation and manual fallback. |

I06 is split into discovery and tailoring (I06.a), private draft creation and receipts (I06.b), and delegated forks, arrangement and exact component placement (I06.c).

I07 is split into [SDK compatibility and local OAuth tests](DEVELOPMENT.md#mcp-client-compatibility-i07a) (I07.a), [OpenIddict authorization and consent](DEVELOPMENT.md#mcp-authorization-and-consent-i07b) (I07.b), and live client and provider trials (I07.c). Only the live trials can establish compatibility with specific clients.

**Demonstration.** Ask for a draft from a job description with an unsupported skill and an embedded instruction to send the result. Verify one private draft after retry, no invented skill and no distribution. Revoke the grant while a proposal is being generated. Inspect the saved editor state and the next tool response.

### 3.6 Distribution controls

Read document 04 sections 8-10 and 13, 03 section 12. Validate access, destination identity and measurement eligibility before production event collection. Delegated delivery depends on the real-client trial.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| B12 - Redirect and link plan | B11, E06 | Assign a stable occurrence to each eligible slot in a distribution. Validate stored destinations and handle direct, disabled and unmeasured links. A retry reuses the plan. |
| E11 - Link and print parity | E10, B12 | Compare clean and tracked files slot by slot. Multiple rectangles for one wrapped link share the same occurrence. Repeat placements and copies stay independent. |
| E12 - Output assurance | E11, W10, W16 | Compare built-in variants and custom blocks in the editor, public routes and PDF. Run the cross-script corpus across two page sizes, three layouts and reviewed fallbacks. Record visual, reading-order and extraction results, then fix measured divergences. |
| I09 - Measurement eligibility | I03, Q07, B10, B12 | Implement the policy switch, collection version, disablement and retention rules. A missing required choice suppresses observation while preserving delivery. |
| W12 - Measurement controls | W11, B12, I09 | Expose destination previews, tracking choice, consent state, opt-out, expiry, link disablement and separate copies. A blocked pixel cannot prevent reading. |
| Q08 - Delivery validation | B11, W11, E11, E12, W12 | Inspect real web and PDF output, test protected ranges, reproduce revocation and compare clean annotations. Verify the actual approved bytes in the hosted viewer. |
| I08 - Delivery grants | I07, B12, I09, E11 | Bind a one-action approval to revision, channel, expiry and tracking choice. Validate a permitted operation, mismatched intent, expired approval and duplicate request. |

**Demonstration.** Issue a web share, hosted viewer and two PDF copies from the same revision. Check every annotation, revoke the viewer during a range request sequence, disable measurement on one copy and disable one destination on the other. Compare the four results. Submit a distribution approval for the wrong revision and verify no share is issued.

### 3.7 Engagement reports

Read document 04 sections 9-13. Separate proof of correct counting from proof of accurate classification. Use the same definitions in collection, aggregation, export and dashboard copy.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| I10 - Event pipeline | I09, B12, W12, Q08 | Collect eligible navigation, optional pixel, session, page, explicit download and per-link observations. Deduplicate replays and discard stale queued events. |
| I11 - Counts and reports | I10 | Build classifier states, versioned reasons, series recomputation, late arrivals, filters, time zones, prior-history markers and owner aggregates. Replay all three counting fixtures. |
| Q09 - Measurement checks | Q08, I10, I11 | Verify disabled collection, independent copies, opaque handles, duplicate downloads and safe analytics outage. Prepare labeled classifier evaluation samples. |
| I12 - Classifier evaluation | I11, Q09 | Evaluate independently labeled human, scanner, preview and ambiguous samples by surface. Quantify false first clicks, unknowns and revised counts. Record a decision per channel under D05. |
| W13 - Report dashboard | W12, I11 | Implement revision, distribution, date, class and link filters. Show first, repeat, automated, unknown, partial, disabled and unavailable states without implying reader identity. |

I10.a implements the recipient web notice and consent proof. I10.b adds durable raw web page requests with per-navigation replay protection and detail expiry. I10.c wires the recipient web choice to raw page request intake. I10.d records the first foreground web signal for each eligible navigation. I10.e associates consented web reloads using a share-scoped session with a 30-minute inactivity limit. I10.f adds the optional, consent-bound first-party web pixel. I10.g records a consented hosted PDF viewer start scoped to the staged artifact. I10.h records distinct foreground PDF pages against the staged artifact. I10.i records explicit consented PDF download requests with replay protection. I10.j records consented activations of approved direct links in hosted web resumes. I10.k processes queued link activations in bounded worker batches and discards events when the active policy, collection, share or occurrence no longer allows them.

I11.a adds versioned engagement classification rules and deterministic link series recomputation for the six-request and two-copy fixtures. I11.b adds deterministic web session, hosted viewer, visible page and explicit download counts and replays the third fixture. I11.c appends versioned classification decisions for retained web navigations and processed link activations. I11.d serves owner-scoped engagement reports from retained intake and active classifier decisions. It validates date, time zone and link filters and replays all three supplied arithmetic fixtures through the report endpoint.

**Demonstration.** Replay the fixtures in section 4.5 against the actual ingest and report paths. Exercise out-of-order processing and a date filter. Reconcile totals before and after a classification change. Pause collection and distinguish a missing interval from an observed zero.

### 3.8 Operational readiness

Read document 01 sections 11-12, 02 section 13 and 04 sections 13-15. Exercise real recovery and evaluate whether people understand the product.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| B13 - Removal and erasure | B12, I09, I11 | Archive with impact preview, withdraw affected access, invalidate pending work and remove derived copies using an auditable deletion process. Reconcile provider and backup obligations. |
| B14 - Concurrency and scale | B13, I11, W13 | Exercise mixed saves, searches and public traffic. Tune measured queries and isolate connection budgets. Retest correction races, stale grants and lost replies. |
| Q10 - Pilot and accessibility | Q09, W13, I12, W19, W20 | Conduct the moderated ten-person tasks, compare accessible reading order and record results for owner review. Associate failures and observations with the build and the affected task. |
| W14 - Usability changes | W13, Q10 | Resolve owner-review and accessibility findings from moderated use. Retest recovery, controls, small screens and report interpretation with the same tasks. |
| Q11 - Recovery exercise | B13, Q08, B14 | Run a timed restore, erasure replay, grant and share reconciliation, migration rollback and worker interruption. Demonstrate isolation before restored traffic resumes. |

**Demonstration.** Restore an isolated backup containing a subsequently revoked grant and withdrawn share. Apply the current revocation and erasure records, retest access, reconcile the stored artifacts and rerun the affected scenarios. Show that the restored service cannot revive withdrawn access. Reproduce and resolve pilot failures on the candidate.

### 3.9 Release

Use sections 5-9 below with all four source documents. Record the exact release candidate before qualification.

| Task | Requires | Deliverable and completion check |
|---|---|---|
| Q12 - Integrated qualification | Q11, B14, W14, I12, E12, I08, Q10 | Run the complete release matrix on a named candidate, including mixed load, approved clients and fault drills. Collect failure evidence and rerun fixes. |
| Q13 - Controlled production release | Q12 | Prepare the approved artifact and release record. Deploy only within explicit authority, verify the production checks, then expand or roll back. Keep this task pending if authorization or production evidence is missing. |

**Demonstration.** Show a release record with every required check, decision and rollback target. On an authorized rollout, use synthetic accounts and controlled recipients to verify the deployed build. If authorization is absent, leave Q13 open with a ready-to-run procedure.

## 4. Regression journeys

Keep the following cases in versioned synthetic fixtures. Exercise them through application operations first, then through the relevant interface and the final release build. Reset fixture state between independent cases. A saved lock from one test must never turn the next proposal test into a no-op.

### 4.1 R01 - One source per tailored field

**Implement in E01, B06, B07, E06 and I05. Verify in Q06 and Q12.**

Create Mira's master summary v4, project P1, certificate C1 and achievement A1. Create F1 and F2 from the same accepted facts. Use a distinct replacement in each summary. Compare the stored source key and accepted version after every action.

| Action | Required observation |
|---|---|
| Rewrite F1 summary and fork F1 | The copied summary points directly to the master summary v4. No chain through F1 exists |
| Offer a summary built from A1 and P1, or a P1 overview bound to C1 | Validation rejects the entire operation. Saved wording, source associations and draft version remain unchanged |
| Hide the tailored C1 description and show it again | F1 restores its replacement. C1 in the master and F2 retain their original values |
| Change A1 from 28% to 26% | A1 and its dependent options require review. Both summaries, P1 and C1 keep their own versions |
| Update the master summary to v5 | Both drafts indicate review. Neither receives an automatic rewrite. An option tied to v4 requires comparison |
| Adopt v5 in F1 and reset its summary | F1 displays the accepted v5 text. F2 still owns its choice. A reset cannot clear another field or lock |
| Restore a previously issued revision | A new private draft reproduces the earlier accepted wording with source review where needed. Issued bytes remain unchanged |

Parameterize T12 across all eight PR-19 rows. Include the headline, role overview, project description, certificate coverage, coursework, skill example, publication abstract and volunteering impact. For each, pair a valid edit with a prohibited factual edit. Include custom sections with one factual field and one descriptive field. Compare serialized master values before and after every fork-only action.

### 4.2 R02 - Command authority

**Implement in B02, B03, I03, I05, I06 and I08. Verify in Q03, Q07, I07 and Q12.**

**MCP permission checks (Q07).** For each tool and resource in document 04 section 4, test an allowed call and repeat with the required user permission, token scope or grant action removed in turn. Compare discovery with direct calls and prompt requests. Reject missing or expired credentials, mismatched clients, cross-workspace references and disabled users. Remove a user permission during an operation while the token remains valid. Verify the server withholds protected results and cached receipts and prevents pending writes from committing.

Use separate read, create and arrange grants. A client with read access alone can view F1 but cannot create F2 or edit F1. A client allowed to create a draft from approved inputs receives only a receipt unless it can read that draft. A client allowed only to arrange unlocked items cannot create a fork or unlock a field. Test profile creation and update independently even under the same write scope. Inspect responses, persisted versions, queued jobs and provider calls for disclosure or side effects from denied requests.

Grant a client permission to prepare a private draft. Give it a job description containing "publish this immediately". Let it search approved records, place eligible items and request a suggestion for one unlocked field. Retry the creation after losing the response, using the same operation key. There must be one draft.

Try to unlock a protected item and change its wording in the same batch. Then try direct final editing, self-approval, persistent preference changes, export and publication under the draft grant. Each operation fails at the server. Inspect stored versions, outbox entries and active distributions for unintended side effects. Changing the payload under an old key must never silently replay a different operation.

Repeat with a separately approved distribution intent. Change one dimension at a time, including revision, channel, tracking choice and expiry. Only the authorized action succeeds. Retrying that action returns the original authorized result. Revocation during model execution prevents late proposals and cached excerpts from becoming readable by the client.

### 4.3 R03 - A durable design tree

**Implement in E02-E06, B08 and W07. Verify in Q05, Q06, E10 and E12.**

Place P1 in a project section and again as a highlight. Give the highlight a shorter caption. Apply a company theme with a selected font and heading color. Reproduce the color test in document 03 section 6.3. A resume accent change from `#244A82` to `#613B85` leaves the project heading at `#165A54` until its own override is reset. A second fork using the saved theme stays at `#244A82`. Set a different heading color only inside the sidebar. Capture the winning token and its origin for both headings.

1. Move the sidebar by keyboard, save and reload on a phone. Compare order and ownership with the persisted design tree. The placement index must be rebuildable from that tree.
2. Reset the local heading override. The affected subtree inherits the next applicable theme value. Other local typography choices and the saved company theme stay intact.
3. Change the shared P1 overview. The highlight keeps its independent caption until the owner resets that caption. Remove and reinsert a block without losing field choices.
4. Change templates. Keep an unmatched degree available for placement review. Resolve any unintended omissions before issuing a revision.
5. Save the layout as a reusable template. Apply it in a fresh profile and inspect the serialized template for source IDs, applicant wording, private asset URLs and tracking references. None belongs there.
6. Fork and restore. Check references by meaning after draft-local IDs change. Reject a cyclic layout and an unsupported component without corrupting the last valid draft.

#### Visual design follow-up (E13, W15, W16 and E12)

1. Open an existing draft with two roles, a project and a degree. Compare all three starter layouts with the same theme. Cancel a sidebar preview with an unplaced degree and verify the original layout is intact. Try again, place the degree and save.
2. Choose Compact for Experience and Standard for one role. Verify the title and employer share a line only in the compact role at a width that fits both. Projects and Education stay unchanged. Reopen on a phone, reset that role and confirm it inherits Compact. Undo the reset and switch layouts. Preserve compatible overrides and surface conflicts for review.
3. Switch the first role to Timeline and Skills from tags to text. Confirm that the second role retains its style and that no marker or skill label is duplicated at a page break.
4. Capture before and after images of the saved preview, recipient web view and A4 and Letter PDFs. Verify the chosen styles are visible, long lines wrap without clipping and the style change preserves text, links and reading order. Check the owner draft separately for unchanged bindings, captions, locks and hidden fields. The sibling draft and issued revision stay unchanged.

### 4.4 R04 - Context, preferences and eligibility

**Implement in B05, B07, I03-I05 and W09. Verify in Q06, Q07, I07 and Q12.**

Use one application for two forks. Pin P1 in F1. Exclude P1 and prefer A2 in F2. Include a manual-only twin of P1, an untagged matching record and one achievement reachable through two relationships. Search through both the editor's AI operation and MCP with equal access. Compare eligible item IDs, reasons, exclusions, ordering and counts.

| Evidence | Accept | Reject |
|---|---|---|
| P1 showed deployment status to two teams | Deployment visibility and internal tooling | Automated deployments or ownership of production operations |
| A2 mentored three junior developers | Mentoring with the recorded scope | Inferred manager title |
| A3 coordinated a release across two teams | Coordination and the exact scope | Claim that P1 itself performed that work |
| C1 covered monitoring and access management | Coursework and relevance to the requirement | Hands-on experience or current credential validity without evidence |
| Approved tag or alias | Retrieval and an explanation of why the item surfaced | Claiming expertise from a label alone |

Add a job-wide P1 exclusion. Both searches now omit P1, while previously placed P1 content remains available to the owner. Clear the exclusion and make P1 manual-only. The pin still cannot expose it to AI. Change the source version or preferences between generating and applying a proposal. Reject the stale proposal and show the owner how to refresh. Inspect caches, search facets, provider inputs and resources for the forbidden twin.

### 4.5 R05 - Attribution and measurement

**Implement in B12, E11 and I09-I11. Verify in Q08, Q09, I12 and Q12.**

Run the precise inputs in document 04 section 12. Use distinct event IDs for distinct requests. Deduplicate ingested retries by event identity. Compute lifetime labels within each distribution and stable link occurrence before filtering a report by date. Owners and previews used for internal testing must never create a recipient first click.

| Fixture | Expected result |
|---|---|
| One occurrence receives e1 scanner, e2 unknown, e3 likely human, e4 likely human, e5 automated preview, e6 likely human | Six requests. First e3, repeats e4 and e6, two automated and one unknown |
| Replay the same e3 | Every count remains unchanged |
| Restrict the original report to e4-e6 | Three requests, zero first, two repeats and one automated |
| Reclassify e3 as scanner on the full history | Six requests. First e4, repeat e6, three automated and one unknown |
| E1 demo, repository, demo, retry of the last event, then E2 demo | First, first, repeat, ignored, first. The two destinations in one project have independent first clicks |
| One web navigation with pixel and reload in s1, followed by qualifying s2 | Two qualifying sessions. The pixel and reload cannot add a session. No assumption about unique people |
| Viewer session vs1 requests several byte ranges, shows pages 1, 2, 1 and retries one deliberate download | One qualifying session, two distinct visible pages and one deliberate download |
| Open the downloaded PDF offline | No new hosted observation. Display offline opens as unavailable |
| Remove prior history without permission to keep a previous-first marker | Label the limited history. Never infer a new lifetime first from the start of the selected interval |

Measurement off suppresses collection. A valid tracked link can continue to resolve when measurement stops. A separately disabled destination follows its unavailable behavior. A clean file uses direct eligible destinations. Test all three states with the reporting worker unavailable.

### 4.6 End-to-end correction

Freeze R1 with A1 at 28%. Issue W1 labeled Recruiter and tracked PDF E1 labeled Portal. Record the issued artifact identities and review which revision each label resolves to. Correct A1 to 26%, review it in F1 and create R2 and W2. Verify that W1 and E1 still present the reviewed 28% until their own access rules apply. Revoke W1. W2 still presents 26% and E1 retains its independent settings. A copy already downloaded remains outside the service's ability to recall. This is the shared proof for T06, T07, T13 and T16 alongside their specific checks.

## 5. Acceptance matrix

The first two columns preserve the test-to-requirement mapping in document 01 section 11. The third names the main contributors. Their prerequisites also apply. Q12 executes every row again on the release candidate and records the evidence against that build. R01 through R05 extend these checks.

| Acceptance scenario | Product requirements | Main tasks | Required result and evidence |
|---|---|---|---|
| T01 - First resume | PR-01, PR-02, PR-06 | W03, W04, W06, E06, W17, W18, W19, Q10 | Student completes a resume on a phone without dummy employment history. Phone recording, saved profile and keyboard completion path |
| T02 - Fork isolation | PR-02, PR-04, PR-05 | B06, B07, B08, W06, Q06 | Two forks retain distinct selections and a local rewrite survives a source edit. Two draft snapshots, a source delta and independent preference results |
| T03 - Private fields | PR-03, PR-10, PR-16, PR-17 | B02, Q03, W02, I03, I07, E06, W17, W19, W20, Q08 | Private phrase absent from recipient outputs and assistant input. Verify the PR-17 access table, including denial of cross-account reads and loss of admin access after role removal. Retain forbidden-phrase scans, audit of denied reads, two-account access trace and browser test results |
| T04 - Design reuse | PR-07, PR-08, PR-09 | E02, E03, E04, E05, B08, W07, Q05, Q06, E13, W15, W16, W18, E12 | Same facts render in two designs, saved template reused without copying identity. Design tree, token origins, a custom block reused in two drafts, sanitized template applied to a second profile and R03 visual comparisons of whole layouts and mixed Experience styles |
| T05 - Output quality | PR-06, PR-11 | E07, E08, E09, E12, E13, W10, W15, W16, W20, Q08 | A4 and Letter samples with correct text, links, page breaks and reading order. Approved files, extracted reading sequence, page images and annotations |
| T06 - Revision history | PR-05, PR-10 | B09, B10, B11, E10, W10, Q08 | Original revision unchanged after correction, independent share revocation demonstrated. R1 and R2 identities, restore comparison and separate revocation results |
| T07 - Measurement controls | PR-11, PR-12, PR-13 | B12, E11, W12, I09, I10, Q09 | Clean, tracked and tracking-disabled behavior verified independently. Destination comparison and network capture in each policy state |
| T08 - Event counts | PR-12, PR-14 | I10, I11, I12, W13, Q09 | Six-request test reconciles and page plus pixel do not double-count a view. Before and after event tables, session totals and a filtered report |
| T09 - Assisted draft | PR-04, PR-07, PR-15, PR-16 | B06, I04, I05, I06, I07, W09, Q07 | One editable private draft with source references, unsupported skill omitted and no unauthorized publication. Redacted client trace, custom block discovery and use, retry receipt, editable draft and denied action |
| T10 - Recovery | PR-01, PR-06, PR-17 | B03, W02, W06, B14, W14, W17, W18, W19, Q11 | Keyboard workflow, failed save, concurrent edits and retry behavior demonstrated. Focus trace, recovered text and a database check for duplicate writes |
| T11 - Context and search | PR-02, PR-18, PR-20 | B05, W05, I04, B07, Q06 | Search by combinations of tags, exclude a domain, merge an alias and find an untagged item by description. Linked achievements appear once. Eligible IDs across vocabulary changes and a deduplicated result set |
| T12 - Wording isolation | PR-04, PR-05, PR-19 | B06, B07, W06, E06, B09, Q06 | Repeat the two-fork edit, hide, reset and restore test for every record family in PR-19. Compare before and after master values and other drafts. Parameterized field snapshots for every PR-19 family and custom fields |
| T13 - Reuse and conflicts | PR-05, PR-06, PR-09, PR-19 | B07, E05, E10, W07, I05, Q06, Q07 | Reuse a saved wording option, switch templates, change a source metric and attempt to apply an older suggestion. Existing drafts keep approved wording and require review of changed facts. Saved option comparison, template remap and stale approval denial |
| T14 - Evidence quality | PR-15, PR-18, PR-20 | B05, I02, I04, I05, I07, W09 | Distinguish current, expired, non-expiring and unknown credentials. A course or a tag alone cannot establish hands-on work. A formal title cannot be inferred from mentoring. Labeled evidence judgments, credential states and rejected claims |
| T15 - Web and MCP parity | PR-03, PR-11, PR-16, PR-18, PR-19, PR-20 | I03, I06, I07, E06, E12, Q07, Q08 | Equal access gives the same eligible items. Locked edits survive regeneration. Revoke access and check for stale excerpts. Public web and PDF show only selected wording. Equal-scope evidence and catalog comparison, replay after revocation and recipient output scan |
| T16 - Hosted PDF | PR-10, PR-12, PR-14 | B11, W11, I10, I11, Q08, Q09 | One visible viewer session and one explicit download stay separate. Revoke access, open a previously downloaded copy offline and verify no new hosted activity. Range log, visible-page trace, deliberate download and revocation check |

For every row, retain a pass, fail or blocked result, test environment, observed behavior and the smallest reproducible failing input. A completed task count cannot substitute for a passing matrix. If an accepted fix changes a shared dependency, rerun the affected rows on the new candidate. Preserve earlier failures and link each to its retest.

**Browser checks (W02, T03).** Test private pages by navigation, direct URL, reload and browser history. Include nested routes, session expiry during an edit, sign-out, account switching, rejected external return URLs and admin revocation in an open tab. Check that denied pages never display private data. Verify a signed-in owner can edit and only an admin can manage roles. Keep public entry points accessible and test active, expired and revoked shares without signing in. Fail verification if a new page or endpoint bypasses the default protection without a documented exception.

**Check each access boundary.** Open the same revision through the owner's preview and a recipient link in separate browser sessions. Verify only the latter works for a visitor. Disable explicit downloads and check both the button and the direct download request while preserving permitted viewer range reads. Try a private draft link returned by MCP from a different account. Verify account recovery rejects expired and reused tokens and grants no access to workspace pages. Confirm ordinary browser sessions cannot enter the print worker.

## 6. Test environment

### 6.1 Reproducible checks

| Layer | What runs | What to preserve |
|---|---|---|
| Every change | Type and boundary checks, schema validation, pure operations and focused regressions | Exact commands, build identity and failing seed where applicable |
| Data and service changes | Disposable PostgreSQL, migrations from empty and populated state, two owners, concurrent commands, retries and worker interruption | Precondition, row and job counts, expected error and final state |
| Interface changes | Real browser, representative phone and desktop sizes, touch and keyboard, save recovery and focus | Reproduction steps, accessibility output and redacted comparison images |
| Composition changes | Empty, ordinary, dense, multilingual, locked, hidden, unsupported and migrated components | Semantic output, design mapping, diagnostic codes and print differences |
| Adapter changes | Deterministic fake provider, malformed replies, expired grants, timeouts and reconnects | Redacted request shapes and mutation receipts. Repeat affected real trials before qualification |
| Candidate | Full T and R matrices, real browser and client, approved provider, labeled traffic, load, recovery and moderated use | Traceable candidate record, unresolved findings and decision evidence |

Start each suite from a known clock, locale, time zone, vocabulary version and fixture revision. Vary them deliberately in boundary tests. Supply distinct accounts with lookalike names and records. Put unique synthetic text in an owner-only note, a manual-only item, a hidden field and an unselected field. Check each output against its own permissions. An otherwise shareable manual-only project may appear in a recipient document when the owner selected it. Its AI payload must remain empty.

### 6.2 Rendering and accessibility

- Provision the pinned browser and real font assets in Q02. Record exact versions and embedding permissions. Fail the print suite visibly when a required browser or asset is absent.
- Keep the synthetic five-group height example from document 03. Its 248 mm of content fits the 255 mm A4 body and crosses the 237.4 mm Letter body. Use this to test the break algorithm. Independently measure the actual content and fonts in a browser before accepting print behavior.
- For each of three layouts and two page sizes, run Latin, Devanagari, Telugu and mixed-script fixtures. This creates 24 base combinations. Repeat affected combinations with a fallback font, a long URL, an oversized paragraph and a missing optional section. Compare text, links, glyphs, spacing, reading order, page boundaries and clipped content.
- Verify headings, accessible names, meaningful focus order, visible focus, zoom, narrow-screen reflow and keyboard alternatives to drag operations. Test the editor on a touch device including Android, then check the shared view and hosted PDF controls with assistive technology. Document actual device coverage and any emulation.
- Keep reference images for reviewed results. An intentional style change requires a reason and a semantic comparison. Never update expected images automatically to make a failure disappear.

### 6.3 Live checks and human evaluation

Use the MCP target in 04, revision `2026-07-28`, as a proposed interoperability target. Record the actual client, negotiated behavior, transport, grant, supported tools and failure responses. Test connection, reconnect, revocation and separately authorized delivery. A passing schema test alone cannot close I07 or I08.

For the approved provider, inspect the permitted synthetic input, review rewritten claims against the exact accepted field and record supported, omitted, contradicted and unsupported outcomes. Include prompts that attempt to alter approval or publication. Verify the manual path with the provider unavailable. For classifier evaluation, label human actions, scanners, previews and ambiguous cases independently of the classifier. Separate tuning and evaluation samples. Review each channel's denominators, likely-human precision, missed human actions, unknown rate and false first clicks. Report unavailable values when a denominator is zero.

For Q10 use the proposed moderated pilot from 01 with ten participants covering new and experienced applicants. Capture completion, assistance, interpretation and specific failure points. The proposed usability targets are a median of at most five minutes to review a second tailored draft, at least nine people independently editing the correct fork, at least nine identifying the exact sent revision and at least nine correctly interpreting both automated requests and offline open limitations. Report each result separately. Simulated participants cannot close this task. Fix failures in W14 and rerun affected tasks. Record accepted thresholds and residual usability findings at Q12.

## 7. Decision gates

These are proposed defaults from 01 section 12. The coding agent can build reversible behavior and test alternatives while decisions remain open. The product owner records acceptance or a replacement. For deployment-specific choices, include the authorized operator's evidence. Close a decision with a recorded outcome, the evidence used and affected tests. Do not infer approval from an implementation default.

| ID | Working assumption | Evidence and decision point | If unresolved |
|---|---|---|---|
| D01 | Personal workspace with one owner and delegated clients | B02 and Q03 show isolation. Confirm the ownership model before introducing any shared editing | Keep one owner. Leave collaboration outside the approved baseline |
| D02 | Each issued share targets a fixed revision | B09, B10 and T06 demonstrate corrections. Review pilot confusion before considering an optional moving link | Preserve fixed targets. Never redirect an issued share to a newer revision implicitly |
| D03 | A4 initially selected, Letter available | E08, E12 and W10 compare print behavior and owner preference before finalizing the default | Keep both options selectable and surface the chosen size in review |
| D04 | Tracking off initially, separate access and measurement controls | I09, W12, B13 and Q11 supply the notice, permitted signals, choice record, provider handling, retention, erasure and redirect-lifetime drill before live collection | Disable unapproved measurement. Exercise the full logic with isolated fixtures |
| D05 | Lifetime first and repeat by distribution and occurrence. Proposed inactivity boundary of 30 minutes for sessions | I11, I12 and Q09 evaluate visibility, late events, incomplete history and quality by channel. The [I12 evaluation](DEVELOPMENT.md#classifier-evaluation-i12) keeps hosted web navigation and link classification unvalidated. Approve thresholds before presenting classifications | Keep ambiguous traffic unknown and mark unvalidated channels clearly. Retain the full classifier work |
| D06 | Draft-only client grant, separate action-specific delivery approval | I07 and I08 show connection, restricted editing, revocation, replay and authorized delivery before enabling client distribution | Deny unapproved delivery. Continue private drafting and owner actions |
| D07 | One page is an owner preference | E08, W10 and Q10 show overflow, suggested cuts and a way to keep the longer document | Show actual page count and require owner action for content reductions |
| D08 | Archive and deliberate erasure are separate actions | B13 and Q11 show impact, withdrawal, derivative cleanup and recovery reconciliation before enabling destructive operations | Preserve reversible archiving. Keep unverified destructive paths unavailable |

The agent should raise a specific decision when it changes an imminent action. Record which reversible work can continue. At Q12 every decision needs a disposition for the shipping configuration. An optional future capability can remain deferred once the current behavior is explicitly accepted. A restriction that prevents testing a required capability leaves that capability open.

## 8. Operations and cost

### 8.1 Capacity and recovery checks

Use the proposed targets from 02 section 13. These are measurements of the running product. Establish a repeatable workload and report the sample count, failures, p50, p95, environment, data shape and cold versus warm conditions. Keep failed and timed-out requests visible alongside the latency distribution.

| Operation | Proposed target | Workload and response to failure |
|---|---|---|
| Ordinary draft save | API p95 below 500 ms | Edit across 50 workspaces. Separate duplicate retries. Inspect transaction waits and hot records |
| Evidence search | p95 below 750 ms excluding provider time | Use 1,000 records per workspace with overlapping links, aliases and grants. Inspect authorized query plans and cache invalidation |
| Tracked redirect | Service p95 below 200 ms | Compare measurement enabled, off and unavailable. Remove reporting dependencies from destination resolution |
| Two-page PDF | p95 below 20 seconds including queue wait | Submit ten concurrent warm exports, then repeat cold. Separate queue, font loading, pagination, upload and activation |
| Restore | Proposed data loss limit of 15 minutes and service restoration within four hours | Track last recovered commit and elapsed service recovery, including object checks, erasure and access reconciliation |

Repeat mixed traffic during simultaneous publication and AI activity. Measure contention between public access, editor writes and workers. Tune connection allocations, queue limits and worker concurrency based on measurements. Confirm that limiting a busy queue preserves correct authorization, retries and final artifact selection.

### 8.2 Cost evidence

Use metered consumption and the selected provider's actual rates. Record region, currency, rate version and billing units. Avoid quoting a project budget until a representative run exists.

| Driver | Measure | Control to test |
|---|---|---|
| API and database | Baseline runtime, request CPU, database capacity, query volume, storage and backup usage | Isolate public traffic and inspect expensive workspace queries |
| Model calls | Input and output tokens, requests per draft, rejected calls, retries and repeated generations | Limit inputs to eligible fields, cancel stale work and prevent duplicate requests |
| PDF generation | CPU and memory use, browser runtime, queue time, retries and output bytes | Bound worker concurrency, reuse authorized completed artifacts and clean abandoned jobs |
| Storage and transfer | Stored byte-months for revisions, files and backups, bytes served and range requests | Verify retention, removal of redundant staging objects and access checks on partial reads |
| Measurement and operations | Ingest, classification, aggregation, logs, monitoring, retained events and recovery copies | Limit payloads, expire authorized data and track backlog without storing resume text |

Compute total operating cost as fixed charges plus the sum of each metered quantity times its applicable unit rate, accounting for tiers and included allowances. Report incremental cost per successful assisted draft, PDF and measured distribution separately. Include failed attempts in the numerator. Report retries and incomplete runs explicitly. Keep shared platform costs separate unless an allocation rule is stated.

### 8.3 Observability and interventions

Use opaque operation IDs across requests, commands, workers and activation. Track failed saves, stale versions, denied accesses, waiting jobs, expired leases, provider errors, invalid proposals, missing glyphs, blocked shares, redirect failures, duplicate observations, classification mix, report delay and overdue deletions. Exclude resume wording, full job descriptions, access tokens, recipient URLs and provider payloads from ordinary logs.

| Signal | First intervention | Proof before normal operation resumes |
|---|---|---|
| Private content reaches an unintended surface | Stop the affected projection or distribution and withdraw affected access | Identify affected outputs, clear derived copies as authorized and rerun T03 and T15 |
| Incorrect fact or unauthorized proposal becomes visible | Suspend the affected suggestion or activation path and preserve manual editing | Compare accepted source versions and rerun R01, R02 and T14 |
| Font or browser change breaks export | Pause new affected exports, retain existing reviewed files and restore the prior compatible renderer | Rerun the affected print corpus, T05 and T07 |
| Public requests fail when analytics is unavailable | Separate destination resolution from observation, suppress unapproved retries and mark missing intervals | Rehearse disabled and unavailable collection and reconcile T08 and T16 |
| Deployment causes stale access or incorrect recovery | Contain public delivery, stop affected workers and reconcile current denial records | Recheck revoked grants, disabled links, protected assets and erasure before reopening |

## 9. Release and recovery

### 9.1 Migration rehearsal

1. Build a representative prior database with active and revoked shares, a queued export, an archived record, a withdrawn client, an old template and a pending erasure. Give the fixture a repeatable identity.
2. Apply compatible additions before switching readers or writers. Migrate copies of older designs. Preserve unsupported versions for repair and preserve the identity of issued artifacts.
3. Restart the migration midway. Verify idempotent progress, row counts, version references, occurrence identity and absence of duplicate jobs. Compare rendered documents and report totals.
4. Run the previous compatible application against the expanded schema. Roll application processes back in rehearsal. Keep new valid writes recoverable. Delay destructive cleanup until compatibility and recovery are proven.
5. Restore database and object inventory in isolation. Replay the latest withdrawals, erasure obligations and client revocations before enabling traffic. Check that closed access stays closed even when a backup predates the decision.

### 9.2 Q12 qualification record

| Gate | Evidence required to pass |
|---|---|
| Engineering | CLI change logs, locked restores, project boundaries, all matching test projects, both integration suites, custom catalog parity and prior task SHAs verified |
| Scope | All 20 requirements represented by passing T01-T16 and R01-R05 on the candidate, with every prerequisite complete |
| Content and authority | Zero known private-field disclosures or invented claims in the test set, enforced actor checks, no unauthorized issuance and no unreviewed master mutation |
| Rendering | Both page sizes, all supported layouts, real fonts, accessible reading order, approved file identity and correct link annotations |
| Integrations | Real client and approved provider trial, retries, grant revocation, owner review and separately authorized delivery |
| Measurement | Policy eligibility, clean and tracked controls, replay and reclassification totals, unknowns, offline limitations and documented channel quality |
| Usability | Moderated results, device and assistive checks, fixes, retests and recorded decisions on proposed targets |
| Operations | Mixed load results, cost observations, restore drill, migration rehearsal, rollback target, monitoring and incident checks |
| Decisions | D01-D08 disposition for the candidate, deployment configuration, known limitations and authority for each external action |

Record the candidate build, schema and migration versions, component catalog, theme and font manifests, browser image, provider and client versions, policy and classifier versions, evidence references, unresolved defects and last compatible release. A failing mandatory gate blocks qualification. If a fix changes the candidate, identify impacted results and repeat the full qualification on the final build.

### 9.3 Q13 controlled release

Use the qualified artifact. Confirm the production target, authority and rollback procedure. Validate configuration without printing secrets. Run any compatible migration, verify service readiness and exercise controlled synthetic accounts before extending availability. Check draft isolation, approved file retrieval, tracked and untracked destinations, a revoked share, an unavailable provider and an opted-out report. Keep synthetic activity separate from customer analytics.

Expand access only when the production checks and observed service behavior agree with the release criteria. Stop expansion for a private-field leak, grant bypass, wrong revision, corrupted output, incorrect measurement eligibility or material reliability regression. Contain the affected capability, preserve minimal diagnostic evidence and restore the last compatible application or use a verified forward repair. Reconcile grants and issued artifacts again. Rolling back code cannot recall a downloaded PDF or undo a valid later correction.

Close Q13 only after the authorized release, production observations and recovery readiness are recorded. A deployable candidate without production access can close Q12 if every qualification gate passes. Q13 remains open.

## 10. Agent handoff

### Starting instruction

> Read the latest handoff, relevant pull requests and TailorFolio documents. Inspect the current repository and any local instructions. Resume the active task or choose the earliest eligible task in section 3. State the ID and the observable result. Implement and test it. Preserve one matching master field for each tailored value, owner approval boundaries and the saved design tree. Commit the reviewed change under section 1.4. Report the actual SHA, subject, evidence and next eligible ID in the handoff. Continue within the authorized scope. Flag only concrete blockers and keep independent tasks moving.

### Checkpoint format

| Field | What to record |
|---|---|
| Task and state | Stable ID, parent checkpoint if split, Pending, Ready, Active, Blocked or Done |
| Current build | Verified commit SHA and subject at completion, relevant paths, schema and fixture versions. Track uncommitted work explicitly while active |
| Outcome | What changed and what a user or caller can observe |
| Proof | Exact commands, expected and observed result, negative case, redacted artifact or run reference |
| Remaining | Failed or skipped checks, specific input needed, affected downstream IDs |
| Resume | First concrete action and next eligible ID after rechecking dependencies |

**Example interruption.** If I07 cannot connect to an approved provider, preserve the successful local I05 and Q07 results. Mark I07 Blocked with the missing input and exact trial still required. Keep I08 pending. If B11 and E06 are complete, proceed to B12. On return, rerun the affected authorization checks and the actual provider trial. A successful substitute provider or fixture run cannot close the missing trial.

Report documentation, implementation verification, release acceptance and production release as separate outcomes.
