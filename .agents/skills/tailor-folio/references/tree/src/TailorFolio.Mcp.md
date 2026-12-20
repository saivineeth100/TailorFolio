<!-- skill file map -->
# `backend/src/TailorFolio.Mcp/`

Start here for the `/mcp` transport, bearer authentication and the `list_components` tool.

- [`Program.cs`](../../../../../../backend/src/TailorFolio.Mcp/Program.cs) — Configures stateless Streamable HTTP, registers `CatalogTools` and requires a bearer identity with `catalog.read` on `/mcp`. It does not issue tokens.
- [`TailorFolio.Mcp.csproj`](../../../../../../backend/src/TailorFolio.Mcp/TailorFolio.Mcp.csproj) — Brings in the official ASP.NET Core MCP SDK and connects the host to the application, contracts and startup adapters.
- `Tools/`
  - [`CatalogTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) — Publishes the read-only `list_components` tool, runs the shared `ListComponents` query and returns structured `ComponentList` data.
- [`appsettings.Development.json`](../../../../../../backend/src/TailorFolio.Mcp/appsettings.Development.json) — Sets development logging for the MCP server to Information, with ASP.NET Core at Warning.
- [`appsettings.json`](../../../../../../backend/src/TailorFolio.Mcp/appsettings.json) — Sets the MCP server’s default logging levels and allowed host filter.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Mcp/packages.lock.json) — Locks the MCP server SDK, transport packages and transitive host dependencies.
