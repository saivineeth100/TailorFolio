<!-- skill file map -->
# `backend/src/TailorFolio.Public/`

Hosts recipient-facing HTTP routes. The only current endpoint is the liveness check.

- `Controllers/`
  - [`HealthController.cs`](../../../../../../backend/src/TailorFolio.Public/Controllers/HealthController.cs) — Handles `GET /health/live` with HTTP 204 and an empty body.
- [`Program.cs`](../../../../../../backend/src/TailorFolio.Public/Program.cs) — Registers public controllers, problem details and exception handling, then maps the controller routes.
- [`TailorFolio.Public.csproj`](../../../../../../backend/src/TailorFolio.Public/TailorFolio.Public.csproj) — Builds the recipient web host with Application and Contracts references and no owner API or database adapter.
- [`appsettings.Development.json`](../../../../../../backend/src/TailorFolio.Public/appsettings.Development.json) — Sets development logging for the recipient host to Information, with ASP.NET Core at Warning.
- [`appsettings.json`](../../../../../../backend/src/TailorFolio.Public/appsettings.json) — Sets the recipient host’s default logging levels and allowed host filter.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Public/packages.lock.json) — Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Public`.
