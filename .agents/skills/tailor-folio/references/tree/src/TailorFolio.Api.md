# `backend/src/TailorFolio.Api/`

Starts one host for owner controllers, public controllers and `/mcp`.

- [OperatorCommand.cs](../../../../../../backend/src/TailorFolio.Api/OperatorCommand.cs) - Handles offline administrator bootstrap, homepage publication and withdrawal with a separate database credential.
- `Controllers/`
  - [GrantsController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/GrantsController.cs) - Lists, approves and revokes client grants with the owner session and workspace identity.
  - [`CustomComponentsController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/CustomComponentsController.cs) - Saves and reads exact custom component versions through the owner session and antiforgery policy.
  - [`DesignStudioController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/DesignStudioController.cs) - Opens the owner studio, previews candidates, applies templates and saves library versions.
  - [`DraftDesignsController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/DraftDesignsController.cs) - Loads the active or a historical design, saves a candidate at the expected draft version and serves separate owner and recipient previews.
  - [`RevisionsController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/RevisionsController.cs) - Serves owner-only review, freeze, historical recipient bundles, restore previews, restore and profile revision impact routes. Exposes homepage status and publication to administrators.
  - [DistributionsController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/DistributionsController.cs) - Exposes link plan reads and per-occurrence disablement. Lists, issues and withdraws revision shares and activates or downloads their PDFs through the owner session.
  - [`DesignsController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/DesignsController.cs) - Requires `catalog.read` and `kind=component`, forwards cancellation to `ListComponents` and returns built-in and authorized workspace versions.
  - [`PageAccessController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/PageAccessController.cs) - Returns 204 for an application cookie with the requested workspace role. Checks current `User` for editing and `Admin` for management.
- [`Program.cs`](../../../../../../backend/src/TailorFolio.Api/Program.cs) - Handles the isolated `--queue-once` and `--check-worker` entry points. Initializes both databases before HTTP startup or exits after `--migrate-only`. Registers local requirement extraction, the catalog and account store, cookie and bearer policies, MCP tools, owner and public routes, profile, evidence and approval enum serialization, problem details and development OpenAPI endpoint. Logs denied API reads by route template and status.
- [`TailorFolio.Api.csproj`](../../../../../../backend/src/TailorFolio.Api/TailorFolio.Api.csproj) - Builds the ASP.NET Core controller host with OpenAPI and EF design tooling. References the MCP and Public libraries, contracts, application and startup adapters.
- [`appsettings.Development.json`](../../../../../../backend/src/TailorFolio.Api/appsettings.Development.json) - Sets development logging for the owner API to Information, with ASP.NET Core at Warning.
- [`appsettings.json`](../../../../../../backend/src/TailorFolio.Api/appsettings.json) - Sets the owner API's default logging levels and allowed host filter.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Api/packages.lock.json) - Locks the API's OpenAPI, EF design-time and transitive runtime dependencies.
- [AccountController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/AccountController.cs) - Handles account creation, verification, sessions and workspace reads. Suppresses recovery mail and password resets for the shared editor.
- [AdminController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/AdminController.cs) - Lists account metadata including email for administrators and serializes audited role changes.
- [OwnerSessions.cs](../../../../../../backend/src/TailorFolio.Api/OwnerSessions.cs) - Validates the session, stamp and live roles on each cookie request.
- [OperationsController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/OperationsController.cs) - Derives the owner and web client, maps print default changes to HTTP results and recovers authorized receipts.
- [DraftsController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/DraftsController.cs) - Exposes owner-only sample creation, create, fork, list, reopen, compare, edit, option and scoped evidence search routes for private resumes.
  - [ProposalsController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/ProposalsController.cs) - Exposes owner-only suggestion generation, safe gateway timeout responses, private comparison and versioned decisions.
- [ContextController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/ContextController.cs) - Exposes owner-only evidence search, job and requirement review, evidence and vocabulary operations under the workspace with version conflict responses.
- [ProfilesController.cs](../../../../../../backend/src/TailorFolio.Api/Controllers/ProfilesController.cs) - Reads paged owner profiles and maps versioned saves and conflicts to HTTP results.
- [QueueBatch.cs](../../../../../../backend/src/TailorFolio.Api/QueueBatch.cs) - Checks view access without processing work or runs one scheduled worker process with its own database credential, aggregate logging and cleanup.
