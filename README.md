# TailorFolio

The first [roadmap](docs/05-ROADMAP.md) milestone provides a local résumé heading editor, a separate recipient sample and a read-only component catalog.

Use the [code map](docs/CODEMAP.md) to find a feature, open the files that implement it and locate its tests.

For continuous deployment to [tailorfolio.saivineeth.com](https://tailorfolio.saivineeth.com), follow the [Linux setup and rollback guide](deploy/README.md).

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

Use a Git checkout with the Node tools above, .NET SDK 11.0.101, Git, Bash, Python 3.10 or newer, OpenSSL, curl and a running local Docker engine. On Linux x64 the security check downloads actionlint 1.7.12 and verifies its SHA-256 digest. On other platforms install actionlint on your PATH. Run `scripts/verify.sh` from the repository root. The workflow checks ignore rules and project boundaries, restores locked packages, builds the solution, checks formatting, runs the backend tests and builds and tests all six Angular projects.

The [backend test script](scripts/test-backend.sh) creates a disposable PostgreSQL database on an ephemeral loopback port, applies the catalog migration, checks for model drift, runs all 13 test assemblies and stops the container. It overrides the connection string for the test process. Test results stay in the ignored `backend/TestResults/` folder.

## Pull requests and CI

Open a task branch against `main` and include the roadmap ID in the title. Opening a PR against `main`, reopening it or pushing another commit to it triggers one run with three parallel jobs. Feature branch pushes have no separate push run. A push to `main` verifies the merged commit. A new PR revision cancels obsolete runs. Run stages locally with `scripts/verify.sh STAGE`, in the order shown within each job.

| Job | Stages | Checks |
|---|---|---|
| Backend | `backend-quality`, `backend-tests` | Locked restore, architecture, analyzers, build and formatting, xUnit, migrations, API and MCP |
| Angular | `frontend-quality`, `frontend-tests` | Locked install, imports, ESLint and template accessibility, Prettier, strict builds and Vitest |
| Dependency and workflow checks | `security` | actionlint, npm audit and transitive NuGet audit. High and critical advisories fail CI |

The job summaries show test counts and measured line coverage. The run retains TRX, JUnit and Cobertura reports for seven days. Missing, empty or skipped tests in a project fail verification. Coverage describes the code exercised by the runners, with backend tests, migrations and generated OpenAPI sources excluded. No percentage threshold applies. Use synthetic data only.

### Solo maintainer setup

1. In [Codex code review settings](https://chatgpt.com/codex/settings/code-review), enable automatic review for `saivineeth100/TailorFolio`. Use `@codex review` as a PR comment for an on-demand review. Review guidance lives in [AGENTS.md](AGENTS.md). No OpenAI API key is used by CI.
2. After the first successful **CI Passed** check, run `scripts/protect-main.sh --apply` once with Bash, jq and a GitHub CLI login with repository administration access. Run `scripts/protect-main.sh --check` to verify the rules. The helper creates the **TailorFolio main** ruleset if absent. It leaves existing rules intact. Inspect conflicting rules in [GitHub rulesets](https://github.com/saivineeth100/TailorFolio/settings/rules).
3. The ruleset requires an up-to-date PR, **CI Passed** from GitHub Actions and resolved review discussions. It requires **zero approvals**, blocks branch deletion and force pushes, and grants no bypass. Address findings and resolve discussions yourself. Codex does not have to approve the PR. Use **Squash and merge** once the checks pass.

The PR template and weekly Dependabot configuration take effect on the default branch. Required checks and automatic reviews are separate account or repository settings.

### Verified commits

GitHub signs the new commit created by **Squash and merge** in its web interface. Existing commits keep their original signatures. For individually signed commits on your own machine, use Git 2.34 or newer and an SSH signing key. Register only its public key as a **Signing Key** in [GitHub SSH settings](https://github.com/settings/keys). Use a verified GitHub email or your account's GitHub-provided noreply address.

With the signing key loaded into your local SSH agent, set the following in this checkout. Adjust the path for your key.

```bash
git config --local gpg.format ssh
git config --local user.signingkey "$HOME/.ssh/git_signing.pub"
git config --local commit.gpgsign true
```

Keep the private key on your machine. CI and cloud agents do not need it. Signing is optional for this repository.

## Backend scope

One ASP.NET Core process serves the owner API at `GET /v1/designs?kind=component`, the MCP tool `list_components` at `/mcp` and public liveness at `GET /health/live`. The owner API requires an application cookie and MCP requires a bearer token. Both require `catalog.read` and read the same migrated catalog. The integration tests issue isolated test credentials. Owner sign-in, remote OAuth and live grants are future tasks. The workers are empty hosts.

For local startup, configure `ConnectionStrings__TailorFolio` outside the repository for a dedicated development database. From `backend/`, restore the tools and packages, apply the migration explicitly and start the shared host.

```bash
dotnet tool restore
dotnet restore --locked-mode
dotnet ef database update --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api
dotnet run --project src/TailorFolio.Api -- --urls http://127.0.0.1:5101
```

Normal host startup never applies migrations. Anonymous requests are denied. Use the integration tests to exercise authenticated requests until account and grant support is ready.
