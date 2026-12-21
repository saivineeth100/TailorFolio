# `backend/tests/TailorFolio.Contracts.UnitTests/`

Checks catalog JSON and offline MCP and model examples against versioned fixtures.

- `Catalog/`
  - [`ComponentListTests.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Catalog/ComponentListTests.cs) - Asserts exact web JSON for the heading fixture, including casing, version and origin. Extra fields fail the test.
- `Integrations/`
  - [`IntegrationExamples.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Integrations/IntegrationExamples.cs) - Loads fresh examples from the guide and fixture, checks Q01 markers and evaluates schemas.
  - [`IntegrationFixtureTests.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Integrations/IntegrationFixtureTests.cs) - Verifies job labels, restricted twins and the reviewed selection.
  - [`McpEnvelopeTests.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Integrations/McpEnvelopeTests.cs) - Checks routing metadata, private creation arguments, response correlation and disclosure controls.
  - [`RewritePayloadTests.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Integrations/RewritePayloadTests.cs) - Exercises a single bound summary, both provider outcomes and invalid or redirected payloads.
- [`TailorFolio.Contracts.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/TailorFolio.Contracts.UnitTests.csproj) - Copies test-only fixtures and the integrations guide to the test output and references JsonSchema.Net and xUnit.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/packages.lock.json) - Pins the test runner, adapter, schema validator and transitive dependencies.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Contracts unit tests. No runner defaults are overridden.
