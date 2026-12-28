---
name: tailor-folio
description: "Find, implement, review and test TailorFolio backend code for C#, ASP.NET Core, EF Core, Identity and MCP. Use the Markdown file guides to locate projects, migrations, workers and tests and keep their descriptions current."
---

# Tailor Folio

Use this skill for the backend only. For a contract change involving the editor also invoke `$tailor-folio-angular`.

## Find code

Use the [backend directory tree](#directory-tree) to choose a project. Each Markdown guide links to source files and explains their behavior. For changes across projects, start with the [task guide](../../../docs/CODEMAP.md#find-code-by-task). Confirm the current implementation before editing.

## Work from verified evidence

- Apply the [shared coding standards](../../../AGENTS.md#shared-coding-standards) when writing or reviewing code.
- Keep backend source, project files, scripts, tests and guides ASCII-only. Use `resume` and `section` or `sections`. Run the [review scan](../../../AGENTS.md#review-guidelines) after staging to catch smart punctuation and UTF-8 BOMs. Preserve Unicode in stored and returned user data.
- Read [C# rules](references/csharp.md) for all backend work. Read [ASP.NET Core rules](references/aspnet-core.md) for controllers, Identity, dependency injection, EF Core, public access and MCP. Inspect the relevant solution and project references before choosing a location.
- Keep domain policy independent of transport and infrastructure. Isolate persistence from external service adapters. Place a capability with its owning code and corresponding tests. Use existing naming and central configuration.
- Keep a tailored value tied to one matching master field. Preserve protected facts, separate local wording, locks, sibling drafts and issued revisions. Never combine independent achievements into a rewrite. Filter permissions before retrieval, projection, counts and model calls.
- For each new behavior, test success and a meaningful denial or failure. Run the affected unit and integration suites and verify nonzero discovery. Follow the shared guide's commit and evidence rules.
- Prefer EF Core for reads and writes. Apply the [persistence and concurrency rules](references/aspnet-core.md#persistence-and-jobs) to tracking, locking and PostgreSQL exceptions.
- Follow [pull request verification](../../../AGENTS.md#pull-request-verification) for the target branch, CI, Codex review and integration on main.

## Maintain the directory tree

Edit the [Markdown guides](../../../docs/CODEMAP.md#update-a-guide) directly as you change backend code. Explain each file's role, including the behavior covered by tests and the schema changes made by migrations. Keep the project links and summaries below current.

## Directory tree

- `backend/`
  - `dev/`
    - [`TailorFolio.AppHost/`](references/tree/dev/TailorFolio.AppHost.md) - Orchestrates PostgreSQL for tests and adds migrations, the API and Angular servers for development.
  - `src/`
    - [`TailorFolio.Api/`](references/tree/src/TailorFolio.Api.md) - Starts one host for owner controllers, public controllers and `/mcp`.
    - [`TailorFolio.Application/`](references/tree/src/TailorFolio.Application.md) - Interprets job requirements, coordinates the shared catalog query and defines matching, batch, receipt and work queue contracts.
    - [`TailorFolio.Contracts/`](references/tree/src/TailorFolio.Contracts.md) - Defines the response shared by the API and MCP clients.
    - [`TailorFolio.Domain/`](references/tree/src/TailorFolio.Domain.md) - Defines approved vocabulary, component keys, scoped resume identities and direct master field bindings.
    - [`TailorFolio.Infrastructure/`](references/tree/src/TailorFolio.Infrastructure.md) - Delivers account codes through SMTP or a private development inbox.
    - [`TailorFolio.Mcp/`](references/tree/src/TailorFolio.Mcp.md) - Start here for the `/mcp` transport, bearer authentication and the `list_components` tool.
    - [`TailorFolio.Persistence/`](references/tree/src/TailorFolio.Persistence.md) - Owns PostgreSQL access, Identity storage, matching history, operation transactions, queue leases and EF migrations.
    - [`TailorFolio.Public/`](references/tree/src/TailorFolio.Public.md) - Supplies recipient-facing controllers to the API host. Serves the homepage, hosted distributions, redirects and PDF ranges.
    - [`TailorFolio.RenderWorker/`](references/tree/src/TailorFolio.RenderWorker.md) - Hosts the isolated rendering process. Stages approved input for browser rendering.
    - [`TailorFolio.ResumeEngine/`](references/tree/src/TailorFolio.ResumeEngine.md) - Validates component recipes and design trees, resolves scoped themes, compiles portable templates and checks wording against accepted sources.
    - [`TailorFolio.Worker/`](references/tree/src/TailorFolio.Worker.md) - Supplies queue processing to the API batch command. Its standalone host is empty.
  - `tests/`
    - [`TailorFolio.Api.IntegrationTests/`](references/tree/tests/TailorFolio.Api.IntegrationTests.md) - Exercises two-account isolation, denial logging, operation recovery and competing workers against PostgreSQL.
    - [`TailorFolio.Api.UnitTests/`](references/tree/tests/TailorFolio.Api.UnitTests.md) - Checks controller delegation and the API response shape.
    - [`TailorFolio.Application.UnitTests/`](references/tree/tests/TailorFolio.Application.UnitTests.md) - Checks manual criteria, parser validation, ordered changes, fingerprints, catalog filtering and cancellation.
    - [`TailorFolio.Contracts.UnitTests/`](references/tree/tests/TailorFolio.Contracts.UnitTests.md) - Guards the public JSON contract consumed by the frontend and MCP.
    - [`TailorFolio.Domain.UnitTests/`](references/tree/tests/TailorFolio.Domain.UnitTests.md) - Checks component keys, scoped identities and workspace constraints on field bindings.
    - [`TailorFolio.Infrastructure.UnitTests/`](references/tree/tests/TailorFolio.Infrastructure.UnitTests.md) - Guards the external adapter library against database and transport dependencies.
    - [`TailorFolio.Mcp.IntegrationTests/`](references/tree/tests/TailorFolio.Mcp.IntegrationTests.md) - Checks SDK discovery, authorization and invocation over Streamable HTTP plus offline job and rewrite contracts.
    - [`TailorFolio.Mcp.UnitTests/`](references/tree/tests/TailorFolio.Mcp.UnitTests.md) - Exercises catalog tool delegation, filtering and cancellation token forwarding.
    - [`TailorFolio.Persistence.UnitTests/`](references/tree/tests/TailorFolio.Persistence.UnitTests.md) - Checks catalog model boundaries without opening a PostgreSQL connection.
    - [`TailorFolio.Public.UnitTests/`](references/tree/tests/TailorFolio.Public.UnitTests.md) - Checks the public controller's liveness response.
    - [`TailorFolio.RenderWorker.UnitTests/`](references/tree/tests/TailorFolio.RenderWorker.UnitTests.md) - Guards the renderer's isolation from profile data and application services.
    - [`TailorFolio.ResumeEngine.UnitTests/`](references/tree/tests/TailorFolio.ResumeEngine.UnitTests.md) - Tests render registrations, tree structure, theme inheritance, template transfer and independent draft wording.
    - [`TailorFolio.Worker.UnitTests/`](references/tree/tests/TailorFolio.Worker.UnitTests.md) - Checks failed processing, rejected activation and worker dependency boundaries.
  - [`Shared files`](references/tree/workspace.md) - Start here for SDK selection, solution membership, shared build settings and test defaults.
