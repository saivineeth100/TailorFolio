<!-- skill file map -->
# `backend/tests/TailorFolio.Public.UnitTests/`

Checks the public host’s liveness response.

- `Controllers/`
  - [`HealthControllerTests.cs`](../../../../../../backend/tests/TailorFolio.Public.UnitTests/Controllers/HealthControllerTests.cs) — Calls `HealthController.Live` directly and requires the empty HTTP 204 response.
- [`TailorFolio.Public.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Public.UnitTests/TailorFolio.Public.UnitTests.csproj) — Builds the Public unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Public.UnitTests/packages.lock.json) — Pins the test runner, adapter and dependencies pulled in by the Public unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Public.UnitTests/xunit.runner.json) — Points to the xUnit runner configuration schema for the Public unit tests. No runner defaults are overridden.
