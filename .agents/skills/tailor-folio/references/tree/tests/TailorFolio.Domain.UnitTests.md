# `backend/tests/TailorFolio.Domain.UnitTests/`

Checks matching vocabulary, component keys and resume identities.

- `Resumes/`
  - [`IdentityTests.cs`](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/Resumes/IdentityTests.cs) - Checks draft and link identity, invalid keys, positive source versions and cross-workspace denial.

- `Catalog/`
  - [`ComponentKeyTests.cs`](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/Catalog/ComponentKeyTests.cs) - Checks value equality across versions and rejection of whitespace-only IDs and version zero.
- [`TailorFolio.Domain.UnitTests.csproj`](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/TailorFolio.Domain.UnitTests.csproj) - Builds the Domain unit tests with xUnit and the Visual Studio test adapter.
- [`packages.lock.json`](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/packages.lock.json) - Pins the test runner, adapter and dependencies pulled in by the Domain unit tests.
- [`xunit.runner.json`](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/xunit.runner.json) - Points to the xUnit runner configuration schema for the Domain unit tests. No runner defaults are overridden.
- `Profiles/`
  - [ProfileTests.cs](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/Profiles/ProfileTests.cs) - Exercises ambiguous and invalid ranges, custom fields and protected attributes.
- `Matching/`
  - [VocabularyTests.cs](../../../../../../backend/tests/TailorFolio.Domain.UnitTests/Matching/VocabularyTests.cs) - Checks alias collisions, invalid origins and distinct counts for changed tags and terms.
