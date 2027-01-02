# Shared files in `backend/`

Start here for SDK selection, solution membership, shared build settings and test defaults.

- `.config/`
  - [`dotnet-tools.json`](../../../../../backend/.config/dotnet-tools.json) - Pins `dotnet-ef` for migrations and `dotnet-coverage` for Cobertura reports.
- [`Directory.Build.props`](../../../../../backend/Directory.Build.props) - Sets .NET 11, C# 15, nullable analysis, deterministic builds, warnings as errors and lockfile generation for the solution.
- [`Directory.Packages.props`](../../../../../backend/Directory.Packages.props) - Enables Central Package Management and pins OpenIddict, JWT validation, the patched BCL cryptography dependency and NuGet versions for all hosts, libraries and tests.
- [`TailorFolio.slnx`](../../../../../backend/TailorFolio.slnx) - Groups production and test projects and builds the development-only Aspire AppHost under `dev/`.
- [`global.json`](../../../../../backend/global.json) - Requires SDK `11.0.101` and disables automatic SDK roll-forward.
- `tests/`
  - [`Directory.Build.props`](../../../../../backend/tests/Directory.Build.props) - Imports the backend defaults, marks test assemblies as non-packable test projects and shares `RuntimeDependencies.cs` across them. Links the database fixture into integration suites only.
  - [`IntegrationHost.cs`](../../../../../backend/tests/IntegrationHost.cs) - Uses the real signing keys for local OAuth tests and isolated JWT metadata for external issuer tests. Configures the restricted grant role. Starts the database-only AppHost through Aspire.Hosting.Testing once per assembly. Exercises private seed roles, password verification, rollback and replay denial. Checks catalog and account model drift, empty rollback, populated replay including studio users, the shared editor and workspace retention and restricted API (including append-only profile and matching grants), audit and deployed worker roles, configures the in-process API with that database and disposes its resources. Creates restricted API and worker logins before applying the same access policy as deployment. Verifies the homepage function grant through the deployment policy and tests measurement rollback after provisioning worker grants.
  - [`RuntimeDependencies.cs`](../../../../../backend/tests/RuntimeDependencies.cs) - Follows dependencies from the product assembly in the resolved runtime graph. This excludes packages used only by the test runner.
