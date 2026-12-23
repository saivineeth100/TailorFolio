# `backend/tests/TailorFolio.Mcp.UnitTests/`

Exercises catalog tool delegation, filtering and cancellation token forwarding.

- [`TailorFolio.Mcp.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/TailorFolio.Mcp.UnitTests.csproj) - Builds the MCP unit tests with xUnit and the Visual Studio test adapter.
- `Tools/`
  - [`CatalogToolsTests.cs`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/Tools/CatalogToolsTests.cs) - Calls `ProjectAsync` with a catalog containing supported and unsupported versions and checks the result and forwarded token.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the MCP unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the MCP unit tests. No runner defaults are overridden.
