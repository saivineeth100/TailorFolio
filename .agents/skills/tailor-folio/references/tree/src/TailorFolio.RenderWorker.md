<!-- skill file map -->
# `backend/src/TailorFolio.RenderWorker/`

Hosts the isolated rendering process. Browser rendering and job handling are still unimplemented.

- [`Program.cs`](../../../../../../backend/src/TailorFolio.RenderWorker/Program.cs) — Creates and runs a generic host for the render process. No rendering service is registered yet.
- [`TailorFolio.RenderWorker.csproj`](../../../../../../backend/src/TailorFolio.RenderWorker/TailorFolio.RenderWorker.csproj) — References only Contracts and .NET hosting so the rendering process stays independent of the application and database.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.RenderWorker/packages.lock.json) — Pins the hosting packages and Contracts graph used by the isolated renderer.
