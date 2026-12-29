# `backend/src/TailorFolio.Infrastructure/`

Delivers account codes through SMTP or a private development inbox.

- [`TailorFolio.Infrastructure.csproj`](../../../../../../backend/src/TailorFolio.Infrastructure/TailorFolio.Infrastructure.csproj) - References Application and Domain so future adapters can implement their interfaces without taking a Persistence dependency.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Infrastructure/packages.lock.json) - Records the resolved NuGet and project dependency graph for locked restores of `TailorFolio.Infrastructure`.
- [AccountMail.cs](../../../../../../backend/src/TailorFolio.Infrastructure/AccountMail.cs) - Delivers account codes using SMTP or development pickup.
- [PrivateObjects.cs](../../../../../../backend/src/TailorFolio.Infrastructure/PrivateObjects.cs) - Stages immutable attempt manifests and removes losing attempts after a terminal decision.
- [StagedSharePdfFiles.cs](../../../../../../backend/src/TailorFolio.Infrastructure/StagedSharePdfFiles.cs) - Starts the E09 worker with the approved input and reads its private staged PDF. Reads the verified page count from the staging manifest.
