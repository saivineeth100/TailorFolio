<!-- skill file map -->
# `backend/src/TailorFolio.Api/`

Start here for `GET /v1/designs`, cookie authentication and validation of the `kind` query parameter.

- `Controllers/`
  - [`DesignsController.cs`](../../../../../../backend/src/TailorFolio.Api/Controllers/DesignsController.cs) — Requires `catalog.read` and `kind=component`, forwards cancellation to `ListComponents` and returns public IDs and versions.
- [`Program.cs`](../../../../../../backend/src/TailorFolio.Api/Program.cs) — Registers the catalog and account store, cookie scheme, scope policy, controller routes, problem details and development OpenAPI endpoint.
- [`TailorFolio.Api.csproj`](../../../../../../backend/src/TailorFolio.Api/TailorFolio.Api.csproj) — Builds the ASP.NET Core controller host with OpenAPI and EF design tooling. References the contracts, application and startup adapters.
- [`appsettings.Development.json`](../../../../../../backend/src/TailorFolio.Api/appsettings.Development.json) — Sets development logging for the owner API to Information, with ASP.NET Core at Warning.
- [`appsettings.json`](../../../../../../backend/src/TailorFolio.Api/appsettings.json) — Sets the owner API’s default logging levels and allowed host filter.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Api/packages.lock.json) — Locks the API’s OpenAPI, EF design-time and transitive runtime dependencies.
