# `backend/src/TailorFolio.ResumeEngine/`

Validates versioned component recipes and keeps local wording separate from the master.

- `Resumes/`
  - [`BoundField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/BoundField.cs) - Accepts wording for one exact source version, preserves visibility and locks on copy, and returns the original field on rejection.
  - [`ResumeOnlyField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/ResumeOnlyField.cs) - Holds original draft text without creating a master binding.
- `Catalog/`
  - [`BuiltIns.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) - Registers exact keys and typed slot schemas for heading, text, spacer, date range, contact item, link and bullet list.
  - [`CustomComponentDefinition.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/CustomComponentDefinition.cs) - Reads bounded recipes of trusted blocks, checks each slot against one field of the selected record kind and applies the existing limits on draft wording.
- [`TailorFolio.ResumeEngine.csproj`](../../../../../../backend/src/TailorFolio.ResumeEngine/TailorFolio.ResumeEngine.csproj) - Limits the rendering library to a single project dependency on Domain.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.ResumeEngine`.
