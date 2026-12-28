# `backend/tests/TailorFolio.Mcp.IntegrationTests/`

Checks SDK discovery, authorization and invocation over Streamable HTTP plus offline job and rewrite contracts.

- [`CatalogTests.cs`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/CatalogTests.cs) - Checks the canonical OAuth challenge, pinned protocol, scoped tool and prompt discovery, and exact catalog resource reads through the SDK. Signed local tokens and PostgreSQL grants exercise the private proposal receipt, replay after revocation and isolation of same-name custom components.
- [`DraftTests.cs`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/DraftTests.cs) - Checks idempotent private creation, exact source and application grants, filtered reads, source corrections, revocation and receipt recovery.
- [`McpFixture.cs`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/McpFixture.cs) - Registers synthetic owners, approves live grants and connects SDK clients with local signed tokens.
- [`TailorFolio.Mcp.IntegrationTests.csproj`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/TailorFolio.Mcp.IntegrationTests.csproj) - Builds the MCP integration tests with xUnit and the Visual Studio test adapter. Hosts TailorFolio.Api with an Aspire.Hosting.Testing database from the AppHost and uses the official MCP client and JsonSchema.Net. Links the versioned job fixture and rewrite schema.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the MCP integration tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the MCP integration tests. No runner defaults are overridden.
- [OfflineFixtures.cs](../../../../../../backend/tests/TailorFolio.Mcp.IntegrationTests/OfflineFixtures.cs) - Runs the local parser on three synthetic jobs. Checks permitted evidence references, unsupported criteria, private controls and valid and malformed single-field rewrite requests without a provider.
