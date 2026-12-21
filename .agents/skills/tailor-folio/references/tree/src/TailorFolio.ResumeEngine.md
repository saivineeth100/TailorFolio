# `backend/src/TailorFolio.ResumeEngine/`

Checks built-in component support and keeps local wording separate from the master.

- `Resumes/`
  - [`BoundField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/BoundField.cs) — Accepts wording for one exact source version, preserves visibility and locks on copy, and returns the original field on rejection.
  - [`ResumeOnlyField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/ResumeOnlyField.cs) — Holds original draft text without creating a master binding.
- `Catalog/`
  - [`BuiltIns.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) — Registers the exact `heading` version 1 key. `CanRender` rejects every other ID or version before the application lists it.
- [`TailorFolio.ResumeEngine.csproj`](../../../../../../backend/src/TailorFolio.ResumeEngine/TailorFolio.ResumeEngine.csproj) — Limits the rendering library to a single project dependency on Domain.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/packages.lock.json) — Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.ResumeEngine`.
