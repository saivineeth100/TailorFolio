# `backend/dev/TailorFolio.AppHost/`

Run the [local stack](../../../../../../docs/DEVELOPMENT.md#run-locally-with-aspire) with Docker and the pinned SDK. The API remains the production entry point.

- [`AppHost.cs`](../../../../../../backend/dev/TailorFolio.AppHost/AppHost.cs) - Requires Development run mode. Starts only PostgreSQL for integration tests. Development waits for PostgreSQL before launching the API and builds the shared libraries. One Angular server on port 4200 serves all frontend routes and proxies backend requests.
- `Properties/`
  - [`launchSettings.json`](../../../../../../backend/dev/TailorFolio.AppHost/Properties/launchSettings.json) - Selects Development and binds the dashboard, telemetry and resource service to HTTPS on localhost.
- [`TailorFolio.AppHost.csproj`](../../../../../../backend/dev/TailorFolio.AppHost/TailorFolio.AppHost.csproj) - References patched YamlDotNet for GHSA-r5w3-c3gf-w53h. Pins CLI selection to the Aspire package, builds the API for EF tooling and disables packing and publishing.
- [`appsettings.json`](../../../../../../backend/dev/TailorFolio.AppHost/appsettings.json) - Sets host and orchestrator logging defaults.
- [`appsettings.Development.json`](../../../../../../backend/dev/TailorFolio.AppHost/appsettings.Development.json) - Sets development logging levels.
- [`aspire.config.json`](../../../../../../backend/dev/TailorFolio.AppHost/aspire.config.json) - Identifies the AppHost project for the Aspire CLI.
- [`packages.lock.json`](../../../../../../backend/dev/TailorFolio.AppHost/packages.lock.json) - Records resolved Aspire and project dependencies for locked restore.
