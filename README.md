# TailorFolio

The first [roadmap](docs/05-ROADMAP.md) milestone provides a local résumé heading editor, a separate recipient sample and a read-only component catalog. See the [implementation tracker](docs/TRACKER.md) for verified behavior and remaining work.

Use the [code map](docs/CODEMAP.md) to find a feature, open the files that implement it and locate its tests.

## Run the samples

Use Node.js 26.15.1 and npm 11.21.3. From the repository root, run the following commands.

```bash
cd frontend
npm ci
for library in core ui-kit resume-components design-studio; do
  npx ng build "$library"
done
npx ng serve editor
```

The editor runs at `http://localhost:4200`. Type a heading, check the preview, then use **Reset heading**. Reloading also discards the change. Run `npx ng serve recipient --port 4201` from a second terminal in `frontend/` to view the independent sample. Both use the same heading component. Neither page loads private account data.

## Verify the baseline

Use a Git checkout with the Node tools above, .NET SDK 11.0.101, Git, Bash, Python 3.10 or newer, OpenSSL and a running local Docker engine. Run `scripts/verify.sh` from the repository root. The workflow checks ignore rules and project boundaries, restores locked packages, builds the solution, checks formatting, runs the backend tests and builds and tests all six Angular projects.

The [backend test script](scripts/test-backend.sh) creates a disposable PostgreSQL database on an ephemeral loopback port, applies the catalog migration, checks for model drift, runs all 13 test assemblies and stops the container. It overrides the connection string for the test process. Test results stay in the ignored `backend/TestResults/` folder.

## Backend scope

The API serves `GET /v1/designs?kind=component` and the separate MCP host exposes `list_components` at `/mcp`. Both require `catalog.read` and read the same migrated catalog. The integration tests issue isolated test credentials. Owner sign-in, remote OAuth and live grants are future tasks. The public host exposes `GET /health/live`. The workers are empty hosts.

For local API or MCP startup, configure `ConnectionStrings__TailorFolio` outside the repository for a dedicated development database. From `backend/`, restore the tools and packages, apply the migration explicitly and start the chosen host.

```bash
dotnet tool restore
dotnet restore --locked-mode
dotnet ef database update --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api
dotnet run --project src/TailorFolio.Api -- --urls http://127.0.0.1:5101
# In a separate shell with the same database configuration
dotnet run --project src/TailorFolio.Mcp -- --urls http://127.0.0.1:5102
```

Normal host startup never applies migrations. Anonymous requests are denied. Use the integration tests to exercise authenticated requests until account and grant support is ready.
