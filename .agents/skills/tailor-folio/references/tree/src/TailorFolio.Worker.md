<!-- skill file map -->
# `backend/src/TailorFolio.Worker/`

Hosts background processing. No job leases or dispatch services are registered yet.

- [`Program.cs`](../../../../../../backend/src/TailorFolio.Worker/Program.cs) — Starts the generic worker host and waits for shutdown. Register background services here.
- [`TailorFolio.Worker.csproj`](../../../../../../backend/src/TailorFolio.Worker/TailorFolio.Worker.csproj) — Adds .NET hosting and the Application dependency for the general worker.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Worker/packages.lock.json) — Locks the hosting packages and application graph used by the general worker.
