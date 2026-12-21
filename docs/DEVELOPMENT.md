# TailorFolio developer guide

For a quick tour of the live samples, see the [README](../README.md). To find a feature and its tests, use the [code map](CODEMAP.md).

## Run the samples locally

The Angular samples run without a backend. Use Node.js 26.15.1 and npm 11.21.3. From the repository root, install the locked dependencies, build the shared libraries and start the editor.

```bash
cd frontend
npm ci
for library in core ui-kit resume-components design-studio; do
  npx ng build "$library"
done
npx ng serve editor
```

Open [the local editor](http://localhost:4200/). Change **Section heading** and check that the preview updates. Select **Reset heading** to restore **Experience**.

To run the recipient sample alongside the editor, open a second terminal at the repository root.

```bash
cd frontend
npx ng serve recipient --port 4201
```

Open [the local recipient sample](http://localhost:4201/). Both apps use the same heading component. The editor keeps changes in memory and the recipient renders fixed sample data. Neither app loads private account data or queries the catalog.

## Run the backend

One ASP.NET Core process serves the read-only component catalog over HTTP and the Model Context Protocol (MCP). The workers are empty hosts.

| Endpoint | Purpose | Access |
|---|---|---|
| `GET /health/live` | Check that the host is running | Public |
| `GET /v1/designs?kind=component` | List components for the owner | Application cookie with `catalog.read` |
| `/mcp` | Call the `list_components` tool | Bearer token with `catalog.read` |

Install .NET SDK 11.0.101 and configure `ConnectionStrings__TailorFolio` outside the repository for a dedicated PostgreSQL development database. From `backend/`, restore the tools and packages, apply the migration explicitly and start the shared host.

```bash
dotnet tool restore
dotnet restore --locked-mode
dotnet ef database update --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api
dotnet run --project src/TailorFolio.Api -- --urls http://127.0.0.1:5101
```

Normal host startup never applies migrations. In another terminal, run `curl -i http://127.0.0.1:5101/health/live` and check for HTTP 204.

Owner sign-in, remote OAuth and live grants are still planned. Use the integration tests to exercise authenticated requests with isolated test credentials.

## Verify the baseline

In addition to the Node.js tools above, install .NET SDK 11.0.101, Git, Bash, Python 3.10 or newer, OpenSSL, curl and Docker. Start the Docker engine before running the checks. On Linux x64 the security check downloads actionlint 1.7.12 and verifies its SHA-256 digest. On other platforms install actionlint on your PATH.

From the repository root, run the full suite.

```bash
scripts/verify.sh
```

The workflow checks ignore rules and project boundaries, restores locked packages, builds the solution, checks formatting, runs the backend tests and builds and tests all six Angular projects.

The [backend test script](../scripts/test-backend.sh) creates a disposable PostgreSQL database on an ephemeral loopback port, applies the catalog migration, checks for model drift, runs all 13 test assemblies and stops the container. It overrides the connection string for the test process. Test results stay in the ignored `backend/TestResults/` folder.

## Acceptance evidence

Run `python3 -m unittest discover -s scripts -v` from the repository root for the Q01 checks. The backend quality stage runs the same suite. It checks that the [product](01-PRODUCT.md#11-release-acceptance), [architecture](02-ARCHITECTURE.md#14-verification) and [roadmap](05-ROADMAP.md#5-acceptance-matrix) agree on all 16 scenarios and cover all 20 requirements. Each [regression journey](05-ROADMAP.md#4-regression-journeys) has a seed and verification tasks. Passing these checks establishes coverage of the plan. Product acceptance requires running the scenarios and journeys against a named build.

Start each case from a fresh parse of [fixture v1](../fixtures/evidence-v1.json). Use its UTC clock, locale, time zone and vocabulary version. Keep the two similar profiles and their identically named projects separate by workspace and owner ID. The regression examples use local aliases such as P1 within one workspace. Create a new revision when inputs or expected outcomes change and retain the old file for replay.

| Test owner | What to verify |
|---|---|
| Matching unit project | Domain, contract or adapter behavior in its owning layer |
| API integration | Controller, Identity and PostgreSQL behavior, including alternating owners once B02 lands |
| MCP integration | SDK discovery, authorization and tool behavior under an equivalent grant |
| Angular project and consuming apps | Interaction, accessibility, owner preview and recipient output |
| Roadmap contributors and verification tasks | Run each applicable T and R case. Q12 repeats all cases on the release candidate |

Plant the fixture markers in their designated fields. The owner may see all their own markers. The sample assistant request grants only the selected field. Recipients may also see the manual-only item when the owner explicitly selects it. Every audience excludes the other workspace. Use `check_output` in [evidence.py](../scripts/evidence.py) on extracted text and assert expected content separately so an empty response cannot establish success. B02 and Q03 exercise live account isolation.

Keep profile text, job descriptions, prompts, cookies, tokens and capability URLs out of test names, assertions, logs, screenshots and reports. Use synthetic data and opaque case IDs. CI scans reports before upload, including failed runs. The scan blocks known fixture markers and malformed XML. Test authors remain responsible for other sensitive values and runner output. To repeat the scan locally after verification, run `python3 scripts/evidence.py backend/TestResults frontend/test-results frontend/coverage`.

Record each executed case in the PR or handoff with its ID, build SHA, fixture revision, environment, command, expected and observed behavior, and pass, fail or blocked outcome. For a failure, include the smallest safe reproduction and link subsequent retests to the original result. For a blocker, name the missing input.

## Pull requests and CI

Open a task branch against `main` and include the roadmap ID in the title. Opening a PR against `main`, reopening it or pushing another commit to it triggers one run with three parallel jobs. Feature branch pushes have no separate push run. A push to `main` verifies the merged commit. A new PR revision cancels obsolete runs. Run stages locally with `scripts/verify.sh STAGE`, in the order shown within each job.

| Job | Stages | Checks |
|---|---|---|
| Backend | `backend-quality`, `backend-tests` | Evidence checks, locked restore, architecture, analyzers, build and formatting, xUnit, migrations, API and MCP |
| Angular | `frontend-quality`, `frontend-tests` | Locked install, imports, ESLint and template accessibility, Prettier, strict builds and Vitest |
| Dependency and workflow checks | `security` | actionlint, npm audit and transitive NuGet audit. High and critical advisories fail CI |

The job summaries show test counts and measured line coverage. The run retains TRX, JUnit and Cobertura reports for seven days. Missing, empty or skipped tests in a project fail verification. Coverage describes the code exercised by the runners, with backend tests, migrations and generated OpenAPI sources excluded. No percentage threshold applies. Use synthetic data only.

### Solo maintainer setup

1. In [Codex code review settings](https://chatgpt.com/codex/settings/code-review), enable automatic review for `saivineeth100/TailorFolio`. Use `@codex review` as a PR comment for an on-demand review. Review guidance lives in [AGENTS.md](../AGENTS.md). No OpenAI API key is used by CI.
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

## Deployment

For server setup, GitHub Actions configuration, health checks and rollback, follow the [Linux deployment guide](../deploy/README.md).

## Project references

- [Product requirements](01-PRODUCT.md) describe the planned workflows and release criteria.
- [Architecture](02-ARCHITECTURE.md) covers data ownership, storage and recovery.
- [Resume engine](03-RESUME-ENGINE.md) defines how content, layout and rendering work together.
- [Integrations](04-INTEGRATIONS.md) covers matching, MCP, sharing and analytics.
- [Roadmap](05-ROADMAP.md) defines task order and engineering rules. Its ASP.NET Core and Angular stack supersedes the original architecture proposal.
