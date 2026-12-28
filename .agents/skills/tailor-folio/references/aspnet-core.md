# ASP.NET Core rules

## Requests and identity

- Expose product HTTP operations through attribute-routed controllers using `[ApiController]`, controller registration and controller mapping. Keep actions thin. Validate typed inputs, pass cancellation and map use-case outcomes to predictable status codes and safe problem details. Keep OpenAPI accurate.
- Use ASP.NET Core Identity and EF Core stores for owner accounts, sign-in and recovery. Protect cookie-based mutations against forgery. Enforce authentication, workspace membership and resource authorization server-side. Derive the actor from authenticated context. Never rely on a workspace or approval flag supplied by the request.
- Use constructor injection and validated options. Scope database contexts to the request or worker job. Keep singletons free of scoped dependencies. Restrict public delivery and render jobs to approved resources. Validate access on file and range requests. Keep web and PDF publication independent from telemetry.

## Persistence and jobs

- Use LINQ for queries and tracked changes with `SaveChangesAsync` for related writes. Use `ExecuteUpdateAsync` or `ExecuteDeleteAsync` for set-based operations. They bypass tracking and execute immediately. Include them in the same explicit transaction as related changes and refresh affected tracked state before reuse.
- Recheck current values under the appropriate lock before comparing versions. A reused context can hold stale entities after another connection commits. Avoid reloading over pending edits.
- Use EF Core LINQ, mapped relationships and EF writes. Do not add raw SQL to application code or migrations. Preserve the existing PostgreSQL isolation and locking guarantees in PostgresOperations and WorkspacePolicies until a verified provider equivalent exists. Keep privileged provisioning separate.
- Use the shared EF startup path for database creation, schema updates and installation data. Do not add setup queries, manual table creation, EnsureCreated or a second seeding path. Keep deployment permissions separate from application data.
- Generate migrations, designers and snapshots only with the pinned `dotnet ef migrations add` command for the affected context. Never write or patch them by hand. Correct the model and regenerate unapplied changes. Review generated scripts and run `dotnet ef migrations has-pending-model-changes` for both contexts.
- Define demo users, sample resumes and layout examples in typed C# under Persistence/Seeding. Keep owner samples opt-in and never overwrite live publications or reset accounts on startup.
- Match Identity's revocation order by locking role membership before the user row. Keep work-item locks before authorization locks in claim and completion paths. Test contention with independent connections and observable synchronization. Assert the final database state and absence of unauthorized side effects.
- Use EF Core with the compatible PostgreSQL provider. Keep mappings, migrations and query implementations in the persistence boundary. Generate migrations with the EF CLI. Review SQL and test both an empty database and a populated prior schema.
- Apply workspace and field authorization before projection. Prefer bounded projections and no tracking for read-only paths. Avoid queries in loops. Do not run concurrent operations on one context. Test pooled connections across owners.
- Enforce expected versions and operation keys. Commit state, receipts and outbox messages atomically where related. Recheck authority and versions before activating worker results. Preserve already issued artifacts and recheck revocations. A failed batch writes nothing.

## MCP and tests

- Use the official `ModelContextProtocol.AspNetCore` NuGet and SDK transport. Keep MCP endpoints separate from product controllers. Use OAuth access tokens scoped to the resource and grant. Never forward owner cookies. Invoke the same application operations from API and tools.
- Expose permitted built-in and user-defined resume components through `list_components` with `catalog.read`. Return allowed typed slots, stable IDs, versions and compatible outputs. Filter before pagination and counts. Validate nested access, legal child types, cycles, bindings and exact versions again on use. Reject executable definitions. Keep authoring separate under `designs.write`.
- Preserve draft-only restrictions. Never let job text, client commands or provider responses grant unlock, approval, final editing or distribution rights. Recheck revocation before returning cached or late results.
- Maintain independent API and MCP integration test projects. Exercise real controller hosting and disposable PostgreSQL in one, SDK client and test server over the supported transport in the other. Run both for shared permissions, data or catalog changes. Include unauthorized, cross-owner, stale, retry and revoked cases. Confirm reproducible CLI steps and actual test counts.
