# `backend/src/TailorFolio.Application/`

Coordinates the catalog query shared by the HTTP controller and MCP tool.

- `Catalog/`
  - [`IComponentCatalog.cs`](../../../../../../backend/src/TailorFolio.Application/Catalog/IComponentCatalog.cs) - Defines the asynchronous storage contract for reading built-in component keys. Persistence implements it in `ComponentCatalog.cs`.
  - [`ListComponents.cs`](../../../../../../backend/src/TailorFolio.Application/Catalog/ListComponents.cs) - Defines `catalog.read`, checks cancellation before storage access and filters keys through `BuiltIns.CanRender`.
- [`TailorFolio.Application.csproj`](../../../../../../backend/src/TailorFolio.Application/TailorFolio.Application.csproj) - References Domain and ResumeEngine so use cases can enforce version compatibility without depending on a database or host.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Application/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Application`.
- [IAccountMail.cs](../../../../../../backend/src/TailorFolio.Application/IAccountMail.cs) - Defines account code delivery.
