<!-- skill file map -->
# Shared files in `backend/`

Start here for SDK selection, solution membership, shared build settings and test defaults.

- `.config/`
  - [`dotnet-tools.json`](../../../../../backend/.config/dotnet-tools.json) — Pins the local `dotnet-ef` tool used to create, inspect and apply migrations.
- [`Directory.Build.props`](../../../../../backend/Directory.Build.props) — Sets .NET 11, C# 15, nullable analysis, deterministic builds, warnings as errors and lockfile generation for the solution.
- [`Directory.Packages.props`](../../../../../backend/Directory.Packages.props) — Enables Central Package Management and selects NuGet versions for all hosts, libraries and tests.
- [`TailorFolio.slnx`](../../../../../backend/TailorFolio.slnx) — Groups the production and test projects that solution-wide build and test commands discover.
- [`global.json`](../../../../../backend/global.json) — Requires SDK `11.0.101` and disables automatic SDK roll-forward.
- `tests/`
  - [`Directory.Build.props`](../../../../../backend/tests/Directory.Build.props) — Imports the backend defaults, marks test assemblies as non-packable test projects and shares `RuntimeDependencies.cs` across them.
  - [`RuntimeDependencies.cs`](../../../../../backend/tests/RuntimeDependencies.cs) — Reads each test assembly’s `.deps.json` so isolation tests can detect forbidden runtime libraries, including transitive dependencies.
