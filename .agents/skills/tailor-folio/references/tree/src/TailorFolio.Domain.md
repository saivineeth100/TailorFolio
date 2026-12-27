# `backend/src/TailorFolio.Domain/`

Defines approved vocabulary, versioned component keys and immutable resume identities.

- `Resumes/`
  - [`FieldIdentities.cs`](../../../../../../backend/src/TailorFolio.Domain/Resumes/FieldIdentities.cs) - Scopes records and drafts to a workspace, fields to their items or master records, and accepted versions to a master field.
  - [`DesignIdentities.cs`](../../../../../../backend/src/TailorFolio.Domain/Resumes/DesignIdentities.cs) - Separates draft nodes and placements from logical links identified by placement and slot.
  - [`FieldBinding.cs`](../../../../../../backend/src/TailorFolio.Domain/Resumes/FieldBinding.cs) - Derives one matching master key from the selected record and draft field. Copies keep the accepted source version within the same workspace.
- `Catalog/`
  - [`ComponentKey.cs`](../../../../../../backend/src/TailorFolio.Domain/Catalog/ComponentKey.cs) - Pairs an ID with a positive version for value equality. Rejects blank IDs and nonpositive versions at construction.
  - [`BlockPresentation.cs`](../../../../../../backend/src/TailorFolio.Domain/Catalog/BlockPresentation.cs) - Names rendering capabilities used by seeded record recipes.
  - [`record-components.json`](../../../../../../backend/src/TailorFolio.Domain/Catalog/record-components.json) - Seeds exact record versions, headings, section names, field groups and supported variants.
  - [`RecordComponents.cs`](../../../../../../backend/src/TailorFolio.Domain/Catalog/RecordComponents.cs) - Validates the embedded record seed and shares its exact component versions across catalog seeding, rendering and variant validation. Also loads the project version used by revision upgrades.
- [`TailorFolio.Domain.csproj`](../../../../../../backend/src/TailorFolio.Domain/TailorFolio.Domain.csproj) - Builds the domain library without project or package dependencies.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Domain/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Domain`.
- `Profiles/`
  - [ProfileRules.cs](../../../../../../backend/src/TailorFolio.Domain/Profiles/ProfileRules.cs) - Validates record families, fields, parents and partial dates. Draft edits, saved options and component slots share the PR-19 wording policy, including protected awarding bodies and editable citation text.
- `Matching/`
  - [Vocabulary.cs](../../../../../../backend/src/TailorFolio.Domain/Matching/Vocabulary.cs) - Validates approved record tags and unambiguous aliases. Compares associations and counts affected records once.
