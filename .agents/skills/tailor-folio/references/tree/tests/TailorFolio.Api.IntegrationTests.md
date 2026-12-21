# `backend/tests/TailorFolio.Api.IntegrationTests/`

Exercises the controller and cookie policy against migrated PostgreSQL.

- [`CatalogTests.cs`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/CatalogTests.cs) - Creates scoped test cookies, checks 401 and 403 responses, public liveness and rejection of cookies on MCP, reads the seeded heading and verifies that a missing, empty or unknown kind returns 400 without changing catalog rows.
- [`TailorFolio.Api.IntegrationTests.csproj`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/TailorFolio.Api.IntegrationTests.csproj) - Builds the API integration tests with xUnit and the Visual Studio test adapter. Adds ASP.NET Core test hosting.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the API integration tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the API integration tests. No runner defaults are overridden.
