# `backend/src/TailorFolio.Mcp/`

Start here for the `/mcp` transport, bearer authentication and the `list_components` tool.

- [`Registration.cs`](../../../../../../backend/src/TailorFolio.Mcp/Registration.cs) - Configures stateless Streamable HTTP, registers `CatalogTools` and validates JWT access tokens and requires an active owner grant plus `catalog.read` on `/mcp`. It does not issue tokens.
- [`TailorFolio.Mcp.csproj`](../../../../../../backend/src/TailorFolio.Mcp/TailorFolio.Mcp.csproj) - References JWT validation and the patched cryptography dependency alongside the official ASP.NET Core MCP SDK and builds a library that depends on Application and Contracts.
- `Tools/`
  - [`CatalogTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) - Publishes the read-only `list_components` tool, checks the live grant before and after the shared `ListComponents` query and returns structured `ComponentList` data for the workspace bound to the grant.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Mcp/packages.lock.json) - Locks JWT validation, cryptography, the MCP server SDK, transport packages and transitive host dependencies.
