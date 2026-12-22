# `backend/src/TailorFolio.Worker/`

Isolated generic host. The production timer uses QueueBatch in a separate process with the Application processor and authorized adapters.

- [`Program.cs`](../../../../../../backend/src/TailorFolio.Worker/Program.cs) - Starts the generic worker host and waits for shutdown. Register background services here.
- [`TailorFolio.Worker.csproj`](../../../../../../backend/src/TailorFolio.Worker/TailorFolio.Worker.csproj) - Adds .NET hosting and the Application dependency for the general worker.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Worker/packages.lock.json) - Locks the hosting packages and application graph used by the general worker.
