# `backend/tests/TailorFolio.Api.IntegrationTests/`

Exercises access policies, operation recovery and competing workers against PostgreSQL.

- [`CatalogTests.cs`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/CatalogTests.cs) - Signs in seeded accounts with different roles, checks independent editor and admin access, 401 and 403 responses, empty public liveness responses and rejection of cookies on MCP, reads seeded and empty catalogs and verifies that a missing, empty or unknown kind returns 400 without changing catalog rows.
- [`TailorFolio.Api.IntegrationTests.csproj`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/TailorFolio.Api.IntegrationTests.csproj) - Builds the API integration tests with xUnit and the Visual Studio test adapter. References ASP.NET Core test hosting, the AppHost and Aspire.Hosting.Testing.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the API integration tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the API integration tests. No runner defaults are overridden.
- [Accounts.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/Accounts.cs) - Exercises registration, codes, real cookies, role changes, antiforgery and tenant isolation on a single connection pool.
- [Operations.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/Operations.cs) - Tests HTTP recovery, RLS, independent writer and worker races, retries, expiry, stale versions and role revocation.
