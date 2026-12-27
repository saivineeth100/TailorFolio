# `backend/src/TailorFolio.Contracts/`

Defines the response shared by the API and MCP clients.

- `Catalog/`
  - [`ComponentList.cs`](../../../../../../backend/src/TailorFolio.Contracts/Catalog/ComponentList.cs) - Defines the `items` response and `ComponentVersion` fields `id`, `version` and `origin`. Custom results include the validated reusable recipe and report `custom` as their origin.
- [`TailorFolio.Contracts.csproj`](../../../../../../backend/src/TailorFolio.Contracts/TailorFolio.Contracts.csproj) - Builds the dependency-free transport types used by the hosts and render worker.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Contracts/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Contracts`.
- `Rendering/`
  - [PdfRenderPackage.cs](../../../../../../backend/src/TailorFolio.Contracts/Rendering/PdfRenderPackage.cs) - Bounds and checks the versioned recipient envelope before it reaches the worker.
