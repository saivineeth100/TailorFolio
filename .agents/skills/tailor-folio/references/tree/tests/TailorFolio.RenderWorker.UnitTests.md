# `backend/tests/TailorFolio.RenderWorker.UnitTests/`

Guards the renderer's isolation from profile data and application services.

- [`DependencyTests.cs`](../../../../../../backend/tests/TailorFolio.RenderWorker.UnitTests/DependencyTests.cs) - Requires RenderWorker and Contracts in the runtime graph and excludes Application, Persistence and Npgsql.
- [`TailorFolio.RenderWorker.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.RenderWorker.UnitTests/TailorFolio.RenderWorker.UnitTests.csproj) - Builds the RenderWorker unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.RenderWorker.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the RenderWorker unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.RenderWorker.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the RenderWorker unit tests. No runner defaults are overridden.
- `Rendering/`
  - [PdfStageTests.cs](../../../../../../backend/tests/TailorFolio.RenderWorker.UnitTests/Rendering/PdfStageTests.cs) - Verifies stable bytes, concurrent retries, cancellation and failed staging.
