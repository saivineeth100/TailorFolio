<!-- skill file map -->
# `backend/src/TailorFolio.ResumeEngine/`

Decides which built-in component versions this renderer can display.

- `Catalog/`
  - [`BuiltIns.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) — Registers the exact `heading` version 1 key. `CanRender` rejects every other ID or version before the application lists it.
- [`TailorFolio.ResumeEngine.csproj`](../../../../../../backend/src/TailorFolio.ResumeEngine/TailorFolio.ResumeEngine.csproj) — Limits the rendering library to a single project dependency on Domain.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/packages.lock.json) — Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.ResumeEngine`.
