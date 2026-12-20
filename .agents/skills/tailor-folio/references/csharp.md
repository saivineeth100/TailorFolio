# C# rules

## Organize and configure

- Locate the owning capability and mirror it in the unit tests. Prefer one focused type per file, file-scoped namespaces matching the folder, PascalCase for public members and camelCase for parameters and locals. Follow formatter and analyzer settings.
- Use the latest mutually compatible stable SDK, framework, provider, tools and packages. Check existing pins and the actual CLI before changing versions. Record compatibility exceptions and restore from committed locks.
- Centralize SDK selection, common MSBuild settings, nullable reference checks, analyzers, package versions and normal imports where supported. Use project-specific global usings for shared imports. Keep transport and ORM namespaces out of pure logic.
- Use `dotnet new`, `dotnet sln add`, `dotnet reference add`, `dotnet package add` and the corresponding remove or update commands supported by the selected SDK. Use local tool manifests. Never edit project references, package manifests, dependency versions or lockfiles by hand or script to install or update dependencies.

## Implement and verify

- Use explicit types for master IDs, placement IDs, versions and link occurrences when mixing them would permit errors. Use immutable records for snapshots and results. Protect mutable invariants with domain methods. Distinguish missing, empty, hidden and reset states.
- Keep reference types nullable only where absence is meaningful. Narrow nulls before use. Avoid blanket null suppression, unchecked casts and mutable global state. Prefer small explicit dependencies over service location.
- Use async I/O through the call chain. Pass cancellation to downstream calls. Avoid blocking waits, unobserved tasks and shared mutable contexts. Dispose resources deterministically. Bound retries and make externally visible operations idempotent.
- Represent partial dates with their precision. Use an injected time source for expiry and UTC instants for events. Preserve recorded units and values in facts. Use stable ordering and tie-breakers in paged results.
- Keep expected business rejections explicit. Translate exceptions at service boundaries. Use structured logs with opaque correlation IDs. Omit secrets, resume content, raw job text, access URLs and model payloads.
- Match each production project with a unit test project under the backend tests folder. Mirror feature paths. Prefer deterministic xUnit cases with clear inputs and observable state changes. Exercise actual SQL, migrations, HTTP and protocol behavior in their respective integration suites.
- Run locked restore when available, build, analyze and test from the correct solution scope. Confirm that each changed project is included and tests ran. Recheck the file map after adding tests or migrations.
