# `backend/tests/TailorFolio.Application.UnitTests/`

Checks catalog filtering, cancellation and job interpretation.

- `Matching/`
  - [RankingTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Matching/RankingTests.cs) - Checks P1, A3 and C1, strict tags, alias precedence, deduplication, partial interval boundaries and credential states.
  - [RequirementTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Matching/RequirementTests.cs) - Covers manual input isolation, malformed proposals, ambiguity and evidence status.

- `Proposals/`
  - [GenerateProposalTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Proposals/GenerateProposalTests.cs) - Checks single-field dispatch, stale or revoked snapshots, cancellation and provider output with a deterministic fixture.
  - [LocalFieldRewriterTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Proposals/LocalFieldRewriterTests.cs) - Checks conservative rewrites and insufficient source for unsupported focus, language, style or length.

- `Catalog/`
  - [`ListComponentsTests.cs`](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Catalog/ListComponentsTests.cs) - Offers two heading versions through a fake catalog. Checks that only supported components are returned, an unsupported catalog yields no substitutes and pre-cancelled calls make zero reads.
- [`TailorFolio.Application.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Application.UnitTests/TailorFolio.Application.UnitTests.csproj) - Builds the Application unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Application.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the Application unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Application.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Application unit tests. No runner defaults are overridden.
- [Operations/CommandTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Operations/CommandTests.cs) - Checks normalized ordered changes, invalid batches and fingerprint scope.
- [AccessTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Grants/AccessTests.cs) - Separates actions with shared scopes, rejects owner-only operations and checks locked batches.

- [Distribution/MeasurementRulesTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Distribution/MeasurementRulesTests.cs) - Checks the version-specific automatic policy, retention bounds, recipient choice, stale versions, trusted signals and preview exclusion.

- [Engagement/ActivitySeriesTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Engagement/ActivitySeriesTests.cs) - Replays the navigation and hosted viewer fixture and verifies replay, anchored session ordering, window boundaries and copy isolation.
- [Engagement/EngagementWindowTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Engagement/EngagementWindowTests.cs) - Checks local-date conversion for 23-hour and 25-hour days and rejects invalid report windows.
- [Engagement/EngagementClassifierTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Engagement/EngagementClassifierTests.cs) - Tests versioned reasons, ambiguous evidence, surface approval and internal exclusion.
- [Engagement/LinkSeriesTests.cs](../../../../../../backend/tests/TailorFolio.Application.UnitTests/Engagement/LinkSeriesTests.cs) - Checks web and PDF request totals after deduplication. Replays the six-request and two-copy fixtures, including late events, reclassification, replays, tied timestamps and incomplete history.
