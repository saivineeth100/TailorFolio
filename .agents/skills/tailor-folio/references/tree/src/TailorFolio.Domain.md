<!-- skill file map -->
# `backend/src/TailorFolio.Domain/`

Owns the identity and validity rules for versioned component keys.

- `Catalog/`
  - [`ComponentKey.cs`](../../../../../../backend/src/TailorFolio.Domain/Catalog/ComponentKey.cs) — Pairs an ID with a positive version for value equality. Rejects blank IDs and nonpositive versions at construction.
- [`TailorFolio.Domain.csproj`](../../../../../../backend/src/TailorFolio.Domain/TailorFolio.Domain.csproj) — Builds the domain library without project or package dependencies.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Domain/packages.lock.json) — Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Domain`.
