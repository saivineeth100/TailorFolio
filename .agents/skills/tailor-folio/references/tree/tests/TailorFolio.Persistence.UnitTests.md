<!-- skill file map -->
# `backend/tests/TailorFolio.Persistence.UnitTests/`

Checks catalog model boundaries without opening a PostgreSQL connection.

- `Catalog/`
  - [`CatalogContextTests.cs`](../../../../../../backend/tests/TailorFolio.Persistence.UnitTests/Catalog/CatalogContextTests.cs) — Inspects the EF model for a single `ComponentKey` entity with the ID and version composite key, excluding account tables.
- [`TailorFolio.Persistence.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Persistence.UnitTests/TailorFolio.Persistence.UnitTests.csproj) — Builds the Persistence unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Persistence.UnitTests/packages.lock.json) — Pins the test runner, adapter and dependencies pulled in by the Persistence unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Persistence.UnitTests/xunit.runner.json) — Points to the xUnit runner configuration schema for the Persistence unit tests. No runner defaults are overridden.
