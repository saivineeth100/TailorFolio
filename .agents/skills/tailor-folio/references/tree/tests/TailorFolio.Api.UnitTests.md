<!-- skill file map -->
# `backend/tests/TailorFolio.Api.UnitTests/`

Checks controller delegation and the API response shape.

- `Controllers/`
  - [`DesignsControllerTests.cs`](../../../../../../backend/tests/TailorFolio.Api.UnitTests/Controllers/DesignsControllerTests.cs) — Supplies a test catalog and verifies that the controller forwards the test cancellation token and maps the exact heading version.
- [`TailorFolio.Api.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Api.UnitTests/TailorFolio.Api.UnitTests.csproj) — Builds the API unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Api.UnitTests/packages.lock.json) — Pins the test runner, adapter and dependencies pulled in by the API unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Api.UnitTests/xunit.runner.json) — Points to the xUnit runner configuration schema for the API unit tests. No runner defaults are overridden.
