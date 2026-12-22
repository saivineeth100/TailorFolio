# `backend/tests/TailorFolio.Worker.UnitTests/`

Checks the general worker's dependency boundary.

- [`DependencyTests.cs`](../../../../../../backend/tests/TailorFolio.Worker.UnitTests/DependencyTests.cs) - Requires Worker and Application and fails if the owner API, Persistence or Npgsql enters the runtime graph.
- [`TailorFolio.Worker.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Worker.UnitTests/TailorFolio.Worker.UnitTests.csproj) - Builds the Worker unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Worker.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the Worker unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Worker.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Worker unit tests. No runner defaults are overridden.
- [ProcessingTests.cs](../../../../../../backend/tests/TailorFolio.Worker.UnitTests/ProcessingTests.cs) - Checks cancellation, failure routing and rejected completion through a fake queue.
