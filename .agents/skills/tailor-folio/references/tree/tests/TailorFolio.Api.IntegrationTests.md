# `backend/tests/TailorFolio.Api.IntegrationTests/`

Exercises two-account isolation, denial logging, operation recovery and competing workers against PostgreSQL.

- [`CatalogTests.cs`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/CatalogTests.cs) - Signs in seeded accounts with different roles, checks independent editor and admin access, 401 and 403 responses, empty public liveness responses and rejection of cookies on MCP, reads seeded and empty catalogs and verifies that a missing, empty or unknown kind returns 400 without changing catalog rows.
- [`TailorFolio.Api.IntegrationTests.csproj`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/TailorFolio.Api.IntegrationTests.csproj) - Builds the API integration tests with xUnit and the Visual Studio test adapter. Links the Q01 evidence fixture and references ASP.NET Core test hosting, the AppHost and Aspire.Hosting.Testing.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the API integration tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the API integration tests. No runner defaults are overridden.
- [Accounts.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/Accounts.cs) - Checks shared editor login, blocked promotion, real cookies, antiforgery, isolation on one reused PostgreSQL session and last-admin races on independent connections.
- [Operations.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/Operations.cs) - Tests tracked defaults across independent writes, HTTP recovery, RLS, independent writer and worker races, retries, expiry, stale versions and a blocked write during Identity role revocation.
- [Isolation.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/Isolation.cs) - Seeds private fixture values and inspects serialized owner, guest, administrator and cross-account responses and logs.
- [PrivateSamplesController.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/PrivateSamplesController.cs) - Exercises workspace row policies before returning synthetic fields and ranged content. Only the isolated test host loads this controller.
- [PrivacyLog.cs](../../../../../../backend/tests/TailorFolio.Api.IntegrationTests/PrivacyLog.cs) - Scans formatted messages, structured values and exceptions without keeping the original text.
