# `backend/src/TailorFolio.Persistence/`

Owns PostgreSQL access, Identity storage, catalog mappings and EF migrations.

- `Catalog/`
  - [`CatalogContext.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/CatalogContext.cs) - Maps the composite ID and version key to `built_in_components`, limits IDs to 100 characters and seeds `heading` version 1.
  - [`ComponentCatalog.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/ComponentCatalog.cs) - Implements `IComponentCatalog` with a no-tracking EF query ordered by ID and version. Passes cancellation to PostgreSQL.
  - `Migrations/`
    - [`20261220004007_InitialCatalog.Designer.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/20261220004007_InitialCatalog.Designer.cs) - Stores EF's generated target model and migration ID for the initial catalog schema.
    - [`20261220004007_InitialCatalog.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/20261220004007_InitialCatalog.cs) - Creates and seeds `built_in_components` in `Up`. Rolling back with `Down` drops the table.
    - [`CatalogContextModelSnapshot.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/CatalogContextModelSnapshot.cs) - Captures the latest catalog model that EF compares against when generating the next migration.
- [`GlobalUsings.cs`](../../../../../../backend/src/TailorFolio.Persistence/GlobalUsings.cs) - Makes the EF Core namespace available throughout this project.
- `Identity/`
  - [`AccountContext.cs`](../../../../../../backend/src/TailorFolio.Persistence/Identity/AccountContext.cs) - Maps accounts, workspaces, sessions, profile records, matching context, print defaults, receipts, audits, events and work items. Sets transaction-local owner identity and locks role changes.
- [`Registration.cs`](../../../../../../backend/src/TailorFolio.Persistence/Registration.cs) - Wires the scoped catalog query, repository and Npgsql contexts. `AddAccountStore` registers the matching store, profile store, operations store and EF Identity store for the API.
- [`TailorFolio.Persistence.csproj`](../../../../../../backend/src/TailorFolio.Persistence/TailorFolio.Persistence.csproj) - Selects the Npgsql EF provider and ASP.NET Core Identity stores and references the application ports and domain types.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Persistence/packages.lock.json) - Locks the PostgreSQL provider, EF Core and Identity storage dependencies for reproducible migrations.
- [20261222015153_Accounts.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222015153_Accounts.cs) - Creates Identity, session, workspace and audit tables and enforces owner isolation. Rollback drops account data.
- [20261222015153_Accounts.Designer.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222015153_Accounts.Designer.cs) - Captures the initial account migration model.
- [AccountContextModelSnapshot.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/AccountContextModelSnapshot.cs) - Tracks schema drift for Identity, profiles, matching and operations.
- [20261222025941_Operations.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222025941_Operations.cs) - Adds five workspace tables with forced owner policies. Downgrade removes all five.
- [20261222025941_Operations.Designer.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222025941_Operations.Designer.cs) - Captures the operations target model.
- `Operations/`
  - [Records.cs](../../../../../../backend/src/TailorFolio.Persistence/Operations/Records.cs) - Maps a workspace change to a version, receipt, audit, event and leased work.
  - [OperationsStore.cs](../../../../../../backend/src/TailorFolio.Persistence/Operations/OperationsStore.cs) - Shares web owner authorization across profile and matching stores. Refreshes tracked defaults under the owner lock and saves changes, receipts, audits and events in one SaveChangesAsync call.
  - [WorkQueue.cs](../../../../../../backend/src/TailorFolio.Persistence/Operations/WorkQueue.cs) - Coordinates dispatch and claims, bounds retries and checks authority before activation.
  - [WorkerSchedule.cs](../../../../../../backend/src/TailorFolio.Persistence/Operations/WorkerSchedule.cs) - Reads due scopes, queue health and terminal decisions from restricted views.
  - [PostgresOperations.cs](../../../../../../backend/src/TailorFolio.Persistence/Operations/PostgresOperations.cs) - Isolates membership-first locking, conflict-safe outbox inserts, skip-locked claims and completion locks within the caller's transaction.
- [20261222050902_PublicEditor.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222050902_PublicEditor.cs) - Seeds the shared editor, User membership and workspace. Rollback removes this account and its dependent rows.
- [20261222050902_PublicEditor.Designer.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222050902_PublicEditor.Designer.cs) - Captures the Identity model at the shared editor migration.
- [20261222063306_ProfileRecords.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222063306_ProfileRecords.cs) - Creates three profile tables with forced workspace policies. Downgrade deletes profile history.
- [20261222063306_ProfileRecords.Designer.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222063306_ProfileRecords.Designer.cs) - Captures the target model for the profile migration.
- [20261222105831_MatchingContext.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222105831_MatchingContext.cs) - Creates five owner-only tables with forced row policies. Downgrade removes matching and application history.
- [20261222105831_MatchingContext.Designer.cs](../../../../../../backend/src/TailorFolio.Persistence/Identity/Migrations/20261222105831_MatchingContext.Designer.cs) - Captures the account model after adding matching context.
- `Profiles/`
  - [ProfileRows.cs](../../../../../../backend/src/TailorFolio.Persistence/Profiles/ProfileRows.cs) - Maps immutable record identities, parent links, revisions, request keys and field values.
  - [ProfileStore.cs](../../../../../../backend/src/TailorFolio.Persistence/Profiles/ProfileStore.cs) - Uses shared web owner authorization, appends a version or recovers a retry and filters fields in PostgreSQL before pagination at the application page size.
- `Matching/`
  - [MatchingRows.cs](../../../../../../backend/src/TailorFolio.Persistence/Matching/MatchingRows.cs) - Maps job, evidence and vocabulary versions, terms and tag associations with workspace keys.
  - [MatchingStore.cs](../../../../../../backend/src/TailorFolio.Persistence/Matching/MatchingStore.cs) - Validates owner references under lock, loads the latest evidence per record for the picker, combines exclusions and appends revisions for saves and undo.
