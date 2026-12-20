<!-- skill file map -->
# `backend/tests/TailorFolio.Mcp.UnitTests/`

Guards the metadata advertised for the catalog tool.

- [`TailorFolio.Mcp.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/TailorFolio.Mcp.UnitTests.csproj) — Builds the MCP unit tests with xUnit and the Visual Studio test adapter.
- `Tools/`
  - [`CatalogToolsTests.cs`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/Tools/CatalogToolsTests.cs) — Reads the SDK attribute on `ListAsync` and checks the name `list_components`, read-only flag and structured content setting.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/packages.lock.json) — Pins the test runner, adapter and dependencies pulled in by the MCP unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Mcp.UnitTests/xunit.runner.json) — Points to the xUnit runner configuration schema for the MCP unit tests. No runner defaults are overridden.
