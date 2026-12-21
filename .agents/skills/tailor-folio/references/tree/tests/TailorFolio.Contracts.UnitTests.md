# `backend/tests/TailorFolio.Contracts.UnitTests/`

Guards the public JSON contract consumed by the frontend and MCP.

- `Catalog/`
  - [`ComponentListTests.cs`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/Catalog/ComponentListTests.cs) - Checks the serialized heading fields, casing, version and origin. Rejects extra fields and allows changes to object property order.
- [`TailorFolio.Contracts.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/TailorFolio.Contracts.UnitTests.csproj) - Builds the Contracts unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the Contracts unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Contracts.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Contracts unit tests. No runner defaults are overridden.
