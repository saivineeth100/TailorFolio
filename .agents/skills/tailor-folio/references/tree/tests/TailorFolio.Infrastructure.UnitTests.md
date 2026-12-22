# `backend/tests/TailorFolio.Infrastructure.UnitTests/`

Guards the external adapter library against database and transport dependencies.

- [`DependencyTests.cs`](../../../../../../backend/tests/TailorFolio.Infrastructure.UnitTests/DependencyTests.cs) - Inspects the runtime graph for Infrastructure and Application and rejects MCP, Persistence and Npgsql dependencies.
- [`TailorFolio.Infrastructure.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Infrastructure.UnitTests/TailorFolio.Infrastructure.UnitTests.csproj) - Builds the Infrastructure unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Infrastructure.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the Infrastructure unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Infrastructure.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Infrastructure unit tests. No runner defaults are overridden.
- [PrivateObjectsTests.cs](../../../../../../backend/tests/TailorFolio.Infrastructure.UnitTests/PrivateObjectsTests.cs) - Checks manifest minimization and denial of unknown jobs.
