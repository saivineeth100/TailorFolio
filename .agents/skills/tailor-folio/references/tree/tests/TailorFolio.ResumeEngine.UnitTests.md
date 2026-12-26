# `backend/tests/TailorFolio.ResumeEngine.UnitTests/`

Tests component support and resume field behavior.

- `Resumes/`
  - [`BoundFieldTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Resumes/BoundFieldTests.cs) - Exercises editing a hidden copy without changing its source draft, direct master bindings, local text, locks and rejection of mismatched or multiple sources.

- `Catalog/`
  - [`BuiltInsTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Catalog/BuiltInsTests.cs) - Checks exact primitive versions, a registration for every record kind and rejection of record keys as primitive recipe slots.
  - [`CustomComponentDefinitionTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Catalog/CustomComponentDefinitionTests.cs) - Checks ordered recipes, typed slots and editable award significance and publication citations. Rejects invalid fields, editable facts, executable properties, duplicate mappings and excessive expansion.
- [`TailorFolio.ResumeEngine.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/TailorFolio.ResumeEngine.UnitTests.csproj) - Builds the ResumeEngine unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the ResumeEngine unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the ResumeEngine unit tests. No runner defaults are overridden.
