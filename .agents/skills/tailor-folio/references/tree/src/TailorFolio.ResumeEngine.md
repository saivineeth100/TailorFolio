# `backend/src/TailorFolio.ResumeEngine/`

Validates versioned component recipes and design trees, resolves styles and keeps local wording separate from the master.

- `Resumes/`
  - [`BoundField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/BoundField.cs) - Accepts wording for one exact source version, preserves visibility and locks on copy, and returns the original field on rejection.
  - [`ResumeOnlyField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/ResumeOnlyField.cs) - Holds original draft text without creating a master binding.
- `Catalog/`
  - [`BuiltIns.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) - Provides typed primitive slots, shared field compatibility checks and exact render versions for primitive and record components.
  - [`CustomComponentDefinition.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/CustomComponentDefinition.cs) - Reads bounded recipes of trusted blocks, checks each slot against one field of the selected record kind and applies the existing limits on draft wording.
- `Designs/`
  - [`DesignTree.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignTree.cs) - Holds immutable design nodes, authorized dependencies, normalized slots, indexes and repair diagnostics.
  - [`DesignResolver.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignResolver.cs) - Validates and styles a whole design. A failure returns the first repair diagnostic.
  - [`DesignGrammar.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignGrammar.cs) - Maps pinned component keys to legal child roles and slot cardinalities.
  - [`DesignValidator.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignValidator.cs) - Checks ordered active and unplaced trees, same-draft bindings, relationships, node ownership, placement identity and bounded expansion.
  - [`ThemeVersion.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/ThemeVersion.cs) - Defines pinned theme and font keys, typed tokens, effective values and reset provenance.
  - [`TokenSchema.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TokenSchema.cs) - Defines system defaults and validates token types, references, units and ranges.
  - [`ThemeResolver.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/ThemeResolver.cs) - Resolves reusable themes, scope overlays, replacements, component defaults and local changes. Reports cycles, font availability, root geometry and each local token's reset value.
- [`TailorFolio.ResumeEngine.csproj`](../../../../../../backend/src/TailorFolio.ResumeEngine/TailorFolio.ResumeEngine.csproj) - Limits the rendering library to a single project dependency on Domain.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.ResumeEngine`.
