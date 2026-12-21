# `backend/src/TailorFolio.Mcp/`

Start here for the `/mcp` transport, bearer authentication and the `list_components` tool.

- [`Registration.cs`](../../../../../../backend/src/TailorFolio.Mcp/Registration.cs) — Configures stateless Streamable HTTP, registers `CatalogTools` and requires a bearer identity with `catalog.read` on `/mcp`. It does not issue tokens.
- [`TailorFolio.Mcp.csproj`](../../../../../../backend/src/TailorFolio.Mcp/TailorFolio.Mcp.csproj) — Brings in the official ASP.NET Core MCP SDK and builds a library that depends on Application and Contracts.
- `Tools/`
  - [`CatalogTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) — Publishes the read-only `list_components` tool, runs the shared `ListComponents` query and returns structured `ComponentList` data.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Mcp/packages.lock.json) — Locks the MCP server SDK, transport packages and transitive host dependencies.
