# `backend/src/TailorFolio.ResumeEngine/`

Validates versioned component recipes and design trees, resolves styles, compiles portable templates and keeps local wording separate from the master.

- `Resumes/`
  - [`BoundField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/BoundField.cs) - Accepts wording for one exact source version, preserves visibility and locks on copy, and returns the original field on rejection.
  - [`ResumeOnlyField.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Resumes/ResumeOnlyField.cs) - Holds original draft text without creating a master binding.
- `Catalog/`
  - [`BuiltIns.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/BuiltIns.cs) - Provides typed primitive slots, shared field compatibility checks and exact render versions for primitive and record components.
  - [`CustomComponentDefinition.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Catalog/CustomComponentDefinition.cs) - Reads bounded recipes of trusted blocks, checks each slot against one field of the selected record kind and applies the existing limits on draft wording.
- `Designs/`
  - [`DesignTree.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignTree.cs) - Holds immutable design nodes, authorized dependencies, column weights, normalized slots, indexes and repair diagnostics.
  - [`DesignResolver.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignResolver.cs) - Validates and styles a whole design. A failure returns the first repair diagnostic.
  - [`DesignGrammar.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignGrammar.cs) - Maps pinned component keys, including inline project links, to legal child roles and slot cardinalities.
  - [`ProjectLinkMigration.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/ProjectLinkMigration.cs) - Upgrades project placements on a copy, adds explicit link nodes for already selected implicit links and reports the node changes.
  - [`DesignValidator.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/DesignValidator.cs) - Checks ordered active and unplaced trees, same-draft bindings, relationships, node ownership, placement identity and bounded expansion. Requires inline project links to belong directly to their project placement. Resolves inherited section variants for compatible record components.
  - [`ThemeVersion.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/ThemeVersion.cs) - Defines pinned theme and font keys, typed tokens, effective values and reset provenance.
  - [`TokenSchema.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TokenSchema.cs) - Defines system defaults and validates token types, references, units and ranges.
  - [`ThemeResolver.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/ThemeResolver.cs) - Resolves reusable themes, scope overlays, replacements, component defaults and local changes. Reports cycles, font availability, root geometry and each local token's reset value.
  - [`TemplateRecipe.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplateRecipe.cs) - Defines portable layouts, repeat slots, reusable dependency approvals and draft review results.
  - [`TemplatePresets.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplatePresets.cs) - Validates starter layout seed data and exposes pinned recipes. Lists the newest starter versions and resolves exact historical versions.
  - [`starter-layouts.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/starter-layouts.json) - Seeds the starter layouts, columns and record slots. Version 2 includes all standard profile kinds and active manual text.
  - [`TemplateCompiler.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplateCompiler.cs) - Checks the recipe and both design snapshots against the authorized catalog and resolves the optional suggested theme.
  - [`TemplateExporter.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplateExporter.cs) - Builds a portable recipe from allowlisted layout, styles and approved dependency versions.
  - [`TemplateRemapping.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplateRemapping.cs) - Moves selected record subtrees by kind and purpose, retains caption keys and keeps unmatched placements recoverable. Retains compatible section defaults and individual variants when changing layouts. Retains active manual blocks in order for recipes that request text.
  - [`TemplateStructure.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Designs/TemplateStructure.cs) - Locates the page and body slots through theme wrappers in a validated design.
- `Documents/`
  - [`DocumentModel.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Documents/DocumentModel.cs) - Defines the versioned input shape, recipient-safe semantic content with print break hints, separate link inventory and private provenance.
  - [`DocumentResolver.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Documents/DocumentResolver.cs) - Validates bindings, caption targets and the saved layout, then produces separate owner, recipient and delegated projections. Applies an explicit allowlist for manual-only fields during an owner revision review.
  - [`DocumentProjection.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Documents/DocumentProjection.cs) - Walks saved child order and resolves visibility, styles, diagnostics and output handles. Marks visible employer text to keep it with the next fragment during pagination.
  - [`DocumentBlocks.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Documents/DocumentBlocks.cs) - Expands seeded and workspace recipes into permitted text and links. Applies seeded presentation to headings, dates and contact groups while preserving field references. Inline project links retain the original field position. Uses the resolved record variant for headings, inline links and record presentation.
  - [`DocumentDestinations.cs`](../../../../../../backend/src/TailorFolio.ResumeEngine/Documents/DocumentDestinations.cs) - Shares approved destination validation with the delivery layer. Validates web destinations and builds direct email and phone actions from contact fields.
- [`TailorFolio.ResumeEngine.csproj`](../../../../../../backend/src/TailorFolio.ResumeEngine/TailorFolio.ResumeEngine.csproj) - Limits the rendering library to a single project dependency on Domain.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.ResumeEngine/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.ResumeEngine`.
