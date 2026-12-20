# TailorFolio implementation tracker

**Review rule.** Pause at the end of each planned PR and wait for the user to resume before starting the next task.

## B01 · Done

Verified implementation commit `19bbad1e1d7180613a9153d85946b58713b64c7a` — chore(repo): scaffold the .NET solution and Angular workspace [B01]

Started from `719905e` with only guidance and planning files. There was no application, dependency graph, CI, test suite or prior schema. This is the first implementation checkpoint for PR-06, PR-07, PR-16 and PR-17. Product acceptance and deployment remain open.

**Outcome.** The owner editor previews and resets a local heading. A separate recipient sample renders the same primitive. A controller and an MCP tool list permitted built-in component versions through a common query. The B01 fixture is `heading@1` in PostgreSQL migration `20261220004007_InitialCatalog`. The database is created only for the test run. Neither host silently applies migrations.

### Solo PR and CI follow-up

Verified commit `98187095e1e444c8f19032fb162a755b1570939e` — ci(repo): verify backend, Angular and dependency checks for solo PRs [B01]. Continues [PR #1](https://github.com/saivineeth100/TailorFolio/pull/1) and its PR-06, PR-07, PR-16 and PR-17 checks. No migration or product behavior changed.

- Local `scripts/verify.sh` passed with zero build warnings or errors, 26 .NET tests across 13 projects and nine Angular tests across six projects. Both integration suites used the disposable migrated PostgreSQL catalog. The added cases cover missing or empty query parameters, unsupported component versions, expired bearer credentials and malformed frontend data.
- ESLint, Prettier, architecture checks, actionlint 1.7.12, npm audit and locked NuGet audit passed. Isolated negative checks rejected missing, empty and skipped reports, invalid TypeScript and formatting, and failed, skipped or cancelled jobs. A simulated ruleset requiring an approval failed the solo policy check.
- Tool changes used `dotnet tool install --local dotnet-coverage` (18.12.0) under backend. Under frontend, ran `npx --no-install ng add angular-eslint@22.8.0 --skip-confirmation --interactive=false`, `npm install --save-dev @vitest/coverage-v8@5.1.2`, `npm pkg set 'scripts.lint=eslint projects --max-warnings=0'` and `npm install --save-dev --save-exact typescript-eslint@8.76.0`. The last change resolved the audit findings from the generator's original selection.
- See [PR checks](https://github.com/saivineeth100/TailorFolio/pull/1/checks) for the remote result and [maintainer setup](../README.md#solo-maintainer-setup) to verify the external ruleset and native Codex setting. The policy requires CI with zero human approvals.

### Original B01 verification

Ran [scripts/verify.sh](../scripts/verify.sh) on a clean export of the Git index in a separate Git directory. The script and [database harness](../scripts/test-backend.sh) contain the exact commands. The GitHub workflow invokes the same script. The [original PR run](https://github.com/saivineeth100/TailorFolio/actions/runs/50562428641) subsequently passed. No external provider trial took place.

| Check | Result |
|---|---|
| Ignore rules and project graph | Generated output, local settings and credentials excluded. Source, EF migration, tool manifest and 25 dependency locks included. No nested Git repository. Forbidden project reference, local package version, version override, owner import and deep imports rejected. |
| Locked .NET restore, build and format | 11 production and 13 test projects. Zero build warnings or errors. 21 tests passed with nonzero discovery in all 13 reports. |
| API and PostgreSQL | Reviewed generated SQL and applied it to a fresh disposable PostgreSQL 18.7 container. No pending model changes. An authorized request returned the seeded component. Invalid kind returned 400 with validation details and unchanged database contents. Missing and insufficient permissions returned 401 and 403. |
| MCP | Official C# client and server 2.5.0 over Streamable HTTP in ASP.NET Core test hosting. Negotiated 2026-07-28, discovered and called `list_components`, verified the exact structured version and origin. Missing and insufficient access denied. An initial assertion assumed a successful call always sets the optional error flag. The corrected check rejects true and requires the expected payload. |
| Angular | Locked npm install, strict settings, Prettier, two applications and four libraries built. Seven tests passed across six targets. Verified HTTP data projection, malformed data rejection, semantic text, input and reset events, and recipient isolation. |
| Browser | Headless Chromium on the production builds at 360 and 1280 pixels. Edited and reset via keyboard, tested 110 unbroken characters for horizontal overflow and verified recipient print visibility. After adding the common favicon, rebuilt and retested both apps, repeated the browser checks and confirmed successful icon requests. |

### Version selection and CLI evidence

Checked the .NET release index and NuGet flat-container indexes, Node distribution index and npm release metadata. Pins are in `backend/global.json`, `backend/Directory.Packages.props`, the local EF manifest, `frontend/.nvmrc`, npm metadata and lockfiles. The database image is pinned by digest.

- .NET SDK 11.0.101, ASP.NET Core, Identity and EF Core 11.0.1, Npgsql EF provider 11.0.0, MCP 2.5.0. xUnit v3 templates and runner package 4.0.4, VS adapter 4.0.2 and Microsoft.NET.Test.Sdk 18.13.0. VSTest reported a temporary artifact directory fallback. All 13 TRX reports were checked independently.
- Node 26.15.1, npm 11.21.3, Angular 22.3.4, CLI and build 22.3.2, TypeScript 6.0.3, Vitest 5.1.2 and jsdom 31.3.0. Angular build requires TypeScript `>=6.0 <6.1`. Recheck TypeScript 7 when that peer range changes. npm reported a deprecated transitive resolver and unapproved optional install scripts. No peer constraints were bypassed.
- Used `dotnet new gitignore` for the root template and extended the exclusions. The SDK defaults to recursively adding referenced projects, causing duplicate project names. Explicit nonrecursive solution addition succeeded. A local MSBuild server connection failed during bootstrap, so verification disables that server.

These are the bootstrap commands grouped by target. The checked-in manifests and solution record the concrete graph. Routine builds use the verification script.

```bash
# From backend/
dotnet new globaljson --sdk-version 11.0.101 --roll-forward disable
dotnet new sln --name TailorFolio
dotnet new buildprops
dotnet new packagesprops
dotnet new tool-manifest --output .config
dotnet tool install --local dotnet-ef --version 11.0.1
dotnet new install xunit.v3.templates@4.0.4
dotnet new xunit3 --help
# Each production project used -n TailorFolio.$name -o src/TailorFolio.$name --no-restore
# classlib for six libraries, webapi --use-controllers --no-openapi for Api and Public,
# web for Mcp, console for both generic hosts. Web templates excluded launch settings.
dotnet new xunit3 --test-runner vstest -f net11.0 --no-restore --no-update-check -n "TailorFolio.$project" -o "$target"
# For every test target, normalize template references through the CLI
for dep in Microsoft.NET.Test.Sdk xunit.runner.visualstudio xunit.v3.mtp-off; do
  dotnet package remove "$dep" --project "$target"
done
for dep in Microsoft.NET.Test.Sdk@18.13.0 xunit.runner.visualstudio@4.0.2 xunit.v3.mtp-off@4.0.4; do
  dotnet package add "$dep" --project "$target" --no-restore
done
# Repeat for each dependency edge and centrally pinned package
dotnet reference add "$dependency" --project "$target"
dotnet package add "$package" --project "$target" --version "$version" --no-restore
dotnet sln TailorFolio.slnx add src/*/*.csproj tests/*/*.csproj --include-references false
dotnet restore
dotnet ef migrations add InitialCatalog --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api --no-build --output-dir Catalog/Migrations
dotnet ef migrations script --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api

# From repository root
npx --yes @angular/cli@22.3.2 new tailorfolio --directory frontend --no-create-application --skip-git --package-manager npm --defaults --interactive=false
cd frontend
for name in editor recipient; do
  npx ng generate application "$name" --routing --style=scss --ssr=false --defaults --skip-install
done
for name in core ui-kit resume-components design-studio; do
  npx ng generate library "$name" --defaults --skip-install
done
npm install
npx ng config schematics.@schematics/angular:component.style scss
# Each generator below was run with --dry-run first
npx ng generate component primitives/heading --project resume-components --standalone --style scss
npx ng generate component controls/action --project ui-kit --standalone --style scss
npx ng generate service catalog --project core
npx ng generate component preview --project design-studio --standalone --style scss
for project in editor recipient; do
  npx ng config "projects.$project.architect.build.options.assets[0].input" public
done
```

### B01 review follow-up · File guides

`c2e5037d46504d82c09c500ce13033e557c4293f` — docs(skills): explain each file in linked Markdown directory trees [B01]

The [code map](CODEMAP.md) connects tasks to source files and tests. The backend and frontend skills link to 32 Markdown guides. At this revision, five guide tests, 21 .NET tests and seven Angular tests passed.

The follow-up review removed the guide generator and its CI checks. Agents now [maintain the guides directly](CODEMAP.md#update-a-guide) and review the links and file descriptions alongside each code change.

### Next eligible work

Paused after B01 for review. On resumption, start **Q01** with versioned fixtures for two isolated workspaces and checks for the requirement and scenario matrix. E01, W01, I01 and B02 are also eligible. Full Identity flows, OAuth, live authorization, publishing and persistent editing are outside this checkpoint.
