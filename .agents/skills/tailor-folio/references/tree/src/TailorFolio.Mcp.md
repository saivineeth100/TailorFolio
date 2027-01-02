# `backend/src/TailorFolio.Mcp/`

Start here for the `/mcp` transport, bearer authentication and the `list_components` tool.

- [`Registration.cs`](../../../../../../backend/src/TailorFolio.Mcp/Registration.cs) - Uses SDK version negotiation for stateless Streamable HTTP, serves one OAuth metadata document at the root and MCP paths for both slash variants behind a loopback HTTPS proxy, returns 503 for discovery when disabled, validates bearer tokens and requires an effective live grant on `/mcp`.
- [`Discovery.cs`](../../../../../../backend/src/TailorFolio.Mcp/Discovery.cs) - Shares registered actions and scopes with the authorization server. Filters SDK tool discovery by the live action set and protects a prompt for reviewing evidence gaps.
- [`TailorFolio.Mcp.csproj`](../../../../../../backend/src/TailorFolio.Mcp/TailorFolio.Mcp.csproj) - References JWT validation and the patched cryptography dependency alongside the official ASP.NET Core MCP SDK and builds a library that depends on Application and Contracts.
- `Tools/`
  - [`CatalogTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/CatalogTools.cs) - Publishes the read-only `list_components` tool, checks the live grant before and after the shared `ListComponents` query and returns structured `ComponentList` data for the workspace bound to the grant.
  - [`CatalogResources.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/CatalogResources.cs) - Exposes the authorized component index and exact listed versions through SDK resources.
  - [`TailoringTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/TailoringTools.cs) - Calls shared delegated evidence search and single-field proposal generation and returns a filtered proposal receipt.
  - [`DraftTools.cs`](../../../../../../backend/src/TailorFolio.Mcp/Tools/DraftTools.cs) - Adapts private draft creation, forking, arrangement, permitted source and placement reads, validation and receipt recovery to MCP.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Mcp/packages.lock.json) - Locks JWT validation, cryptography, the MCP server SDK, transport packages and transitive host dependencies.
