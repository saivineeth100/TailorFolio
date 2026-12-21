# `backend/tests/TailorFolio.ResumeEngine.UnitTests/`

Tests component support and resume field behavior.

- `Resumes/`
  - [`BoundFieldTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Resumes/BoundFieldTests.cs) - Exercises editing a hidden copy without changing its source draft, direct master bindings, local text, locks and rejection of mismatched or multiple sources.

- `Catalog/`
  - [`BuiltInsTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Catalog/BuiltInsTests.cs) - Accepts `heading` version 1 and rejects both a mismatched heading version and an unknown `script` component.
- [`TailorFolio.ResumeEngine.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/TailorFolio.ResumeEngine.UnitTests.csproj) - Builds the ResumeEngine unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the ResumeEngine unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the ResumeEngine unit tests. No runner defaults are overridden.
