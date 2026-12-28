# `backend/tests/TailorFolio.ResumeEngine.UnitTests/`

Tests component support, design resolution, portable templates and resume field behavior.

- `Resumes/`
  - [`BoundFieldTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Resumes/BoundFieldTests.cs) - Exercises editing a hidden copy without changing its source draft, direct master bindings, local text, locks and rejection of mismatched or multiple sources.

- `Catalog/`
  - [`BuiltInsTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Catalog/BuiltInsTests.cs) - Checks exact primitive and project versions, a registration for every record kind and rejection of record keys as primitive recipe slots.
  - [`CustomComponentDefinitionTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Catalog/CustomComponentDefinitionTests.cs) - Checks ordered recipes, typed slots and editable award significance and publication citations. Rejects invalid fields, editable facts, executable properties, duplicate mappings and excessive expansion.
- `Designs/`
  - [`ComponentCorpusTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Designs/ComponentCorpusTests.cs) - Runs the shared Q05 fixture through the design and theme resolver and rejects unavailable field bindings, cyclic graphs, recursive recipes and unsupported versions.
  - [`DesignFixture.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Designs/DesignFixture.cs) - Creates synthetic, draft-scoped nodes, selections and token layers for design tests.
  - [`DesignTreeTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Designs/DesignTreeTests.cs) - Checks ordered slots, repeated placements, unplaced content, compatible fields and relationships, exact custom versions and malformed graphs.
  - [`TemplateCompilerTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Designs/TemplateCompilerTests.cs) - Checks safe portable transfer to a student, ordered layouts, review and recovery of unmatched content, caption identities, and incompatible or unapproved dependencies. Covers current starter placement and version 1 compatibility.
  - [`ThemeTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Designs/ThemeTests.cs) - Checks sibling isolation, scoped preset overlays and replacement, reset provenance, root page constraints, cycles and rejected styles.
- `Documents/`
  - [`DocumentResolverTests.cs`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/Documents/DocumentResolverTests.cs) - Checks reading order, employment header grouping and break hints, compatible seed variants, independent source references, manual approvals, pinned custom slots and missing facts. Scans recipient and assistant projections and tests distinct and invalid destinations. Also checks output parity when implicit project links become explicit.
- [`TailorFolio.ResumeEngine.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/TailorFolio.ResumeEngine.UnitTests.csproj) - Builds the ResumeEngine unit tests with xUnit and copies the Q05 fixture to the test output.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the ResumeEngine unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.ResumeEngine.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the ResumeEngine unit tests. No runner defaults are overridden.
