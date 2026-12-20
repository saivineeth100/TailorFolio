<!-- skill file map -->
# `backend/src/TailorFolio.Persistence/`

Owns PostgreSQL access, Identity storage, catalog mappings and EF migrations.

- `Catalog/`
  - [`CatalogContext.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/CatalogContext.cs) — Maps the composite ID and version key to `built_in_components`, limits IDs to 100 characters and seeds `heading` version 1.
  - [`ComponentCatalog.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/ComponentCatalog.cs) — Implements `IComponentCatalog` with a no-tracking EF query ordered by ID and version. Passes cancellation to PostgreSQL.
  - `Migrations/`
    - [`20261220004007_InitialCatalog.Designer.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/20261220004007_InitialCatalog.Designer.cs) — Stores EF’s generated target model and migration ID for the initial catalog schema.
    - [`20261220004007_InitialCatalog.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/20261220004007_InitialCatalog.cs) — Creates and seeds `built_in_components` in `Up`. Rolling back with `Down` drops the table.
    - [`CatalogContextModelSnapshot.cs`](../../../../../../backend/src/TailorFolio.Persistence/Catalog/Migrations/CatalogContextModelSnapshot.cs) — Captures the latest catalog model that EF compares against when generating the next migration.
- [`GlobalUsings.cs`](../../../../../../backend/src/TailorFolio.Persistence/GlobalUsings.cs) — Makes the EF Core namespace available throughout this project.
- `Identity/`
  - [`AccountContext.cs`](../../../../../../backend/src/TailorFolio.Persistence/Identity/AccountContext.cs) — Keeps the `IdentityUser` model in a dedicated Identity context separate from catalog tables.
- [`Registration.cs`](../../../../../../backend/src/TailorFolio.Persistence/Registration.cs) — Wires the scoped catalog query, repository and Npgsql contexts. `AddAccountStore` registers the EF Identity store for the API.
- [`TailorFolio.Persistence.csproj`](../../../../../../backend/src/TailorFolio.Persistence/TailorFolio.Persistence.csproj) — Selects the Npgsql EF provider and ASP.NET Core Identity stores and references the application ports and domain types.
- [`packages.lock.json`](../../../../../../backend/src/TailorFolio.Persistence/packages.lock.json) — Locks the PostgreSQL provider, EF Core and Identity storage dependencies for reproducible migrations.
