# TailorFolio developer guide

For a tour of the public sample, see the [README](../README.md). To find a feature and its tests, use the [code map](CODEMAP.md).

## Run locally with Aspire

Use .NET SDK 11.0.101, Node.js 26.15.1, npm 11.21.3 and a running Docker engine. From the repository root, prepare a fresh checkout or refresh it after dependency changes.

```bash
(cd frontend && npm ci)
(cd backend && dotnet tool restore && dotnet restore --locked-mode)
```

Start the development stack from the repository root. Running inside `backend/` selects the pinned SDK.

```bash
(cd backend && dotnet run --project dev/TailorFolio.AppHost --no-restore)
```

The first build uses the SDK's `dnx` launcher to fetch the matching Aspire CLI bundle. Open the HTTPS dashboard login link printed in the terminal and keep its token private. If your browser warns about the localhost certificate, follow the [ASP.NET Core development certificate instructions](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#trust-the-aspnet-core-https-development-certificate-on-windows-and-macos).

| Local service | What to expect |
|---|---|
| [Public resume](http://localhost:4200/) | The homepage reads the published bundle without requesting a private session. |
| [Editor](http://localhost:4200/admin/editor/) and [administration](http://localhost:4200/admin/) | The same Angular app loads the workspace on demand and proxies API requests. The router waits for the matching access check to return 204. |
| [API](http://localhost:5101/health/live) | Liveness returns 204. This host also serves `/v1/designs` and `/mcp`. |
| PostgreSQL | Aspire starts PostgreSQL 18 and supplies the connection to the API. The API initializes both EF contexts before serving requests. |

The AppHost builds the four shared Angular libraries at startup. Restart it after changing a library. Press **Ctrl+C** to stop the services and remove the disposable database. Use the [manual backend setup](#run-the-backend) for a persistent development database.

Only PostgreSQL runs in Docker. Integration tests start Aspire automatically and need no running development stack. Production uses native PostgreSQL, systemd and Nginx. The AppHost is excluded from publishing.

## Run the public resume without Aspire

Build the shared libraries using the locked frontend setup, then serve `editor` with the
existing development proxy configured for a migrated local API:

```sh
cd frontend
npm ci
for library in core ui-kit resume-components design-studio; do
  npx ng build "$library"
done
TAILORFOLIO_API=http://127.0.0.1:5101 npx ng serve editor --proxy-config aspire.proxy.cjs
```

Open `http://localhost:4200/` and choose **My resumes**. The same build serves the homepage, workspace, shared resume and PDF viewer. The proxy forwards API, redirect and PDF byte requests to the backend. Follow the [deployment guide](../deploy/README.md#publish-the-homepage-resume) to publish your first approved revision or change the default.

## Test the editor prototype

The editor at `/admin/editor/` requires the `User` role. Administration at `/admin/` requires the `Admin` role. Each role grants access only to its own page. Use the [shared editor login](../README.md#sign-in-to-the-editor) on a migrated installation. The guarded shell checks the page decision and session identity before opening the requested route. After sign-out it clears local drafts and rechecks access. A signed-in user without the requested role sees an access notice.

Use **Create account** with a private address and enter the single-use verification code. **Forgot password?** opens the recovery flow. Development sends codes to the private pickup folder described under Account API. The shared editor is for fictional data only. Apply the WorkspaceMembership migration and deployment grants before using the README credentials. Public accounts cannot request or redeem password recovery codes.

- Open **Print settings** on the editor route. Change the paper, take the network offline and save. Restore connectivity and choose Retry. Check that the selection survived and the saved value returns on reload. Settings persist in the workspace independently of the sample resume.
- Expire the session while editing. The app suspends the editor until the original user signs back in. Verify that another account gets a fresh editor. Switch tabs while typing. The editor should keep focus and content during the background permission and identity check. Browser history restoration still requires full access verification.
- From the admin dashboard, open **Manage users & roles** at `/admin/users/`. Review the account ID and confirm a grant or removal. The server enforces role restrictions. The UI reloads membership after a successful write.

Use a fresh test account with editor access and synthetic details. Anyone with the same shared login can see its saved profile. The editor saves master profiles, job context, print settings and [private drafts](#independent-drafts-b06) on the server.

1. Choose **Add sample resumes** on the empty home screen. Open **.NET SDK Developer**, select a project overview and edit the wording. Save, reload and reopen the draft in Design Studio. Check **FinTech Systems Architect** and **Master profile** for their independent wording.
2. Choose **Create a resume** to select profile fields, or **Copy a draft** to fork a saved resume. Drafts open directly in Design Studio. On phones, choose **Live view** then **Print preview**. Use **Edit fields** for detailed content changes.
3. In a fresh workspace with an incomplete profile, open **Master profile** and add education without employment. Switch sections and return to confirm the values remain.
4. Enter two roles with the same employer, title and dates. Choose **Keep both**. Add two achievements to one role and edit each separately. Check that private notes and evidence stay out of the entry preview.
5. Enter an end date before the start date, then correct it. Try a year or year and month when the exact day is unknown.

6. At phone width, enter a display name, contact email, degree and project. Under **Visibility**, mark these fields eligible, set the degree to manual only and add a private note. Choose **Save profile**, wait for **Saved** and reload. Confirm the controls persisted. Create a draft and check its recipient preview for all four values and the absence of the note.
7. At desktop width, save more than 50 roles and add an achievement to one. Reload and verify the count and parent link. Take the browser offline, edit a role and save. Restore the connection and retry. In a second tab, save another edit to that role. Verify a stale save keeps the local text visible.

New drafts use explicitly selected fields from saved profile records. Existing drafts keep their snapshots. Hidden and private fields stay out of new drafts. Notes and evidence are always private.

The public app reads the separately published database snapshot. The sample action calls `POST /v1/workspaces/{workspace}/resumes/sample` to save a master profile and two private drafts based on the curated public resume in an empty workspace. The backend creates them in one owner-scoped transaction. Retrying returns the saved sample resumes with their current versions. Existing profile records and drafts prevent a new seed.

### Workspaces and membership

Open `/admin/editor?view=workspaces` to list owned and joined spaces. A personal workspace remains private until an admin adds members. New workspaces start with the creator as their owner. Use `/admin/editor?workspace={id}` to open a specific space. A missing membership returns the user to the directory. See [demo roles](../README.md#try-the-public-demo) for a walkthrough.

The following routes require the editor session. Include the antiforgery token on writes.

- `GET /v1/workspaces` lists available workspaces. POST a JSON object with a `name` to create one. The existing `/v1/workspaces/current` endpoint includes all memberships and homepage permissions alongside the default ID.
- `PUT /v1/workspaces/{id}` accepts `name` and `expectedName` for an admin rename. Owners can send `DELETE` to the same path with `expectedName` when `canDelete` is true. A stale name fails with a conflict. Deletion hides the workspace, blocks member and MCP access and withdraws its shared links. The demo studio, workspaces serving the homepage and required personal workspaces are protected.
- `GET /v1/workspaces/{id}/members` lists confirmed members for workspace admins. POST `email`, `role` and `expectedRole` to the same path. Use a null expected role to add a member or a null role to remove one. A conflict requires refreshing the list.
- `GET /v1/workspaces/{id}/library` returns up to 50 saved revisions ordered by creation time and ID. Pass the last ID in `after` for the next page. Editors and admins can filter to versions with link history using `sharing=true`.

A member can read all drafts and versions in that workspace. The built-in Editor and Admin roles edit and share. Reviewer and Admin approve and rename revisions. Custom roles independently select Edit, Share and Approve. Only the owner changes print defaults. Site administrators also administer the demo studio. Other workspaces require explicit access. Workspace membership never replaces a separate MCP grant for the resource, action and fields. The server rechecks both on every delegated call.

#### Role configuration and verification

Use `/v1/workspaces/{id}/permissions` as a workspace admin or `/v1/admin/permissions` as a site admin. Both use the cookie session and require the existing antiforgery header on writes. The server checks the live actor under the scope lock. A successful change returns 204. A conflict requires refreshing current assignments and role versions.

- GET returns custom roles, assignment rows and the latest 100 history entries. The site history includes prior Identity role decisions. Workspace history starts with this migration.
- PUT to the `/roles` suffix with `name`, `rights` and a null `version` to create a role. Supply its current version to edit, or its current version and null rights to delete an unused role. Each scope allows 50 custom roles. Names are immutable.
- PUT to the `/assignments` suffix with `email`, `draft`, `role` and `expectedRole`. Omit draft for site assignments. Use a null expected role for a new assignment or a null role to remove one. The normal members endpoint assigns workspace-wide roles.
- Site rights are `Directory`, `ManageUsers` (requires Directory) and `Audit`. A custom site assignment supplements the User role. Promotion to Admin or removal of User clears it. Verify an audit-only login can open history and cannot list accounts.
- Workspace Edit includes workspace creation of drafts, profile edits and library changes. A resume override can grant only editing of that resume, approval and sharing. It does not grant access to workspace administration, homepage publication or print defaults. Test a Reviewer override for one of an Editor's drafts. Check the sibling remains editable, sharing the first draft fails, and removing the override restores editing. Check existing MCP grants again after changing the assignment.


## Run the backend

One ASP.NET Core process serves the read-only component catalog over HTTP and the Model Context Protocol (MCP). It also hosts account and workspace operations. The private queue worker runs the same binary with `--queue-once` under a separate systemd identity.

| Endpoint | Purpose | Access |
|---|---|---|
| `GET /health/live` | Check that the host is running | Public |
| `GET /v1/access/editor` and `GET /v1/access/admin` | Check page access | Application cookie with the corresponding role |
| `GET` and `POST /v1/workspaces/{workspace}/profile` | Page through editor entries or save one complete revision | Owner with User role and CSRF protection on POST |
| `GET` and `POST /v1/workspaces/{workspace}/print-defaults` | Read or change versioned workspace defaults | Owner with User role and CSRF protection on POST |
| `GET /v1/operations/{id}` | Recover a committed receipt | Owner with User role |
| `GET /v1/designs?kind=component` | List components for the owner | Application cookie with `catalog.read` |
| `/mcp` | Call the `list_components` tool | Signed access token with `catalog.read` and active `list_components` consent |

Install .NET SDK 11.0.101 and configure `ConnectionStrings__TailorFolio` outside the repository for a dedicated PostgreSQL development database. Start PostgreSQL first. The development role needs permission to create a missing database and own its schema. From `backend/`, run the shared host.

```bash
dotnet tool restore
dotnet restore --locked-mode
dotnet run --project src/TailorFolio.Api -- --urls http://127.0.0.1:5101
```

[API startup](../backend/src/TailorFolio.Api/Program.cs) applies the catalog and account migrations in order. EF creates missing databases, tables and initial data. Set `ConnectionStrings__Accounts` only for a separate account database. Both histories are checked on restart. The PublishOnlyApprovedResumes migration clears the previous homepage once. After that migration, restarts leave the selected revision or unpublished state in place. Sample drafts are created only when requested. A migration failure stops startup. Correct the connection or permissions and restart. For a pre-reset database, follow [baseline adoption](../deploy/README.md#baseline-adoption) first.

With the API running, check for HTTP 204 with `curl -i http://127.0.0.1:5101/health/live`. For a separate installation check, `dotnet run --project src/TailorFolio.Api -- --migrate-only` applies and verifies the migrations without serving HTTP.

See [MCP grant enforcement](#mcp-grant-enforcement-i03) for issuer configuration and the isolated authorization tests.

## Verify multilingual printing

Run the Q02 check on Linux x64 with the Node.js and npm versions above. For Ubuntu 24.04, install the system tools once and run the same locked setup as the isolated CI job from the repository root.

```bash
sudo apt-get update
sudo apt-get install -y --no-install-recommends poppler-utils libnss3 libexpat1
(cd frontend && npm ci --no-audit --ignore-scripts)
scripts/verify.sh print
```

After a normal `npm ci` in the frontend workspace, only the last command is needed. The [print check](../frontend/check-print.mjs) loads [print-v1](../fixtures/print-v1.json) using the locale and time zone in [evidence-v1](../fixtures/evidence-v1.json). It prints two synthetic A4 pages in memory. Poppler's `pdftotext` checks the line order and exact Unicode on each page. `pdffonts` checks that each expected face is embedded, subset and mapped to Unicode. Missing assets, substitutions and extra blank pages fail the job.

The npm lockfile supplies the Linux headless shell through `@sparticuz/chromium@158.0.1`. The test checks the running version `158.0.8127.0`. Playwright Core 1.65.0 targets Chromium build 158.0.8127. Later patches 1.65.1 and 1.65.2 target Chromium 159, and 1.66.1 targets 161. Recheck the browser pair when a matching packaged browser is available. No separate browser download or system Chrome is used.

| Fontsource package | Font revision | WOFF2 subset | Weight and style |
|---|---|---|---|
| `@fontsource/noto-sans@5.3.1` | Noto Sans v42 | Latin | 400 normal |
| `@fontsource/noto-sans-devanagari@5.3.2` | Noto Sans Devanagari v33 | Devanagari | 400 normal |
| `@fontsource/noto-sans-telugu@5.3.1` | Noto Sans Telugu v30 | Telugu | 400 normal |

The Noto Project Authors license all three faces under [SIL OFL 1.1](https://openfontlicense.org/), which permits embedding in PDFs. Keep the copyright and license notices from each package's `LICENSE` when redistributing font files.

**Staging isolation.** The print job uses a disposable runner with no deployment environment, application database, identity provider or release artifact access. The local command clears inherited credentials and creates a private temporary home for the browser, then removes it on exit. The browser context is offline, with page scripts and service workers disabled. Use only synthetic input. A hosted staging deployment must have separate databases, file stores, identity settings and credentials as described in [architecture section 13.2](02-ARCHITECTURE.md#132-deployment-and-service-health). This smoke test covers the print environment. Layout and full PDF worker checks follow in E07-E09.

## Verify the baseline

In addition to the Node.js tools above, install .NET SDK 11.0.101, Git, Bash, Python 3.10 or newer, OpenSSL, curl and Docker. Start the Docker engine and install the [Linux print prerequisites](#verify-multilingual-printing) before running the full suite. On Linux x64 the security check downloads actionlint 1.7.12 and verifies its SHA-256 digest. On other platforms install actionlint on your PATH.

From the repository root, run the full suite.

```bash
scripts/verify.sh
```

The workflow checks ignore rules and project boundaries, restores locked packages, builds the solution, checks formatting, runs the backend tests and builds and tests all five Angular projects.

The [backend test script](../scripts/test-backend.sh) runs all 13 test assemblies with coverage. The API and MCP suites each start the database-only AppHost through `Aspire.Hosting.Testing`. Their [fixture](../backend/tests/IntegrationHost.cs) waits for PostgreSQL, checks for model drift, applies, rolls back and reapplies catalog and account migrations, then supplies the isolated connection to the in-process API. Aspire removes each container on teardown. Test results stay in the ignored `backend/TestResults/` folder.

## Acceptance evidence

The Python harness checks mappings for PR-01 through PR-20 across all 16 scenarios and validates task ownership and the five regression seeds. These checks verify the plan and fixture structure. Record product acceptance separately against the build that exercises each behavior.

Run `python3 -m unittest discover -s scripts -v` from the repository root to check fixture isolation, audience permissions and report handling. The backend quality stage runs the same suite. Review the [acceptance matrix](05-ROADMAP.md#5-acceptance-matrix) when requirements change. Product acceptance requires running the scenarios and regression journeys against a named build.

Start each case from a fresh parse of [fixture v1](../fixtures/evidence-v1.json). Use its UTC clock, locale, time zone and vocabulary version. Keep the two similar profiles and their identically named projects separate by workspace and owner ID. The regression examples use local aliases such as P1 within one workspace. Create a new revision when inputs or expected outcomes change and retain the old file for replay.

| Test owner | What to verify |
|---|---|
| Matching unit project | Domain, contract or adapter behavior in its owning layer |
| API integration | Controller, Identity and PostgreSQL behavior, including alternating owners on a pooled connection |
| MCP integration | SDK discovery, authorization and tool behavior under an equivalent grant |
| Angular library and consuming app | Interaction, accessibility, owner preview and recipient output |
| Roadmap contributors and verification tasks | Run each applicable T and R case. Q12 repeats all cases on the release candidate |

Plant the fixture markers in their designated fields. The owner may see all their own markers. The sample assistant request grants only the selected field. Recipients may also see the manual-only item when the owner explicitly selects it. Every audience excludes the other workspace. Use `check_output` in [evidence.py](../scripts/evidence.py) on extracted text and assert expected content separately so an empty response cannot establish success. The account integration tests exercise live account isolation.

Keep profile text, job descriptions, prompts, cookies, tokens and capability URLs out of test names, assertions, logs, screenshots and reports. Use synthetic data and opaque case IDs. CI scans reports before upload, including failed runs. The scan blocks known fixture markers and malformed XML. Test authors remain responsible for other sensitive values and runner output. To repeat the scan locally after verification, run `python3 scripts/evidence.py backend/TestResults frontend/test-results frontend/coverage`.

Record each executed case in the PR or handoff with its ID, build SHA, fixture revision, environment, command, expected and observed behavior, and pass, fail or blocked outcome. For a failure, include the smallest safe reproduction and link subsequent retests to the original result. For a blocker, name the missing input.

### Q03 isolation checks

Run `scripts/verify.sh backend-quality` and `scripts/verify.sh backend-tests` from the repository root. For a focused rerun from `backend/` after building, use the following command.

```bash
dotnet test tests/TailorFolio.Api.IntegrationTests --no-build --filter 'FullyQualifiedName~Isolation|FullyQualifiedName~Accounts'
```

The suite uses migrated PostgreSQL and signed-in clients. The pooled test checks the server process ID and an empty workspace view before each owner switch. The role race disables pooling for its own test host. Missing and swapped antiforgery tokens must fail without changing assignments. Both admins may request removal at once, but exactly one must remain.

For T03, two Q01 owner-note values occupy the disposable accounts' private phone fields. Only the isolated test host registers the sample controller. It joins those values through the workspace row policy and serves the same synthetic bytes for full and partial reads. This probes the current access boundary ahead of profile, object storage and public share delivery. Repeat these checks against those product routes when available.

| Caller | Expected observation |
|---|---|
| Owner with User role | Own field and asset return 200. A valid byte range returns 206. |
| Other owner, including an admin | Private workspace, field, asset, range and print defaults return 404. |
| Missing or expired session | Private reads return 401. |
| Admin without User role | Management remains available. Private assets, workspace reads and self-granted access return 403. |
| Demoted admin with the same cookie | Management reads and writes return 403. |

The API emits `PrivateReadDenied` for GET responses with status 401, 403 or 404 under `/v1`. The event uses the route template and status only. The test scans headers, bodies, structured logs, formatted messages and exceptions, retaining denial counts and a leak flag. Keep fixture values out of assertions and shared reports.

### Offline integration fixtures

[Integration v1](../fixtures/integration-v1.json) supplies three synthetic jobs. J1 distinguishes required hands-on work from related coursework and includes an embedded publication instruction. J2 expects an untagged PostgreSQL match through the Postgres alias. J3 has no eligible match. The permitted facts and restricted controls are separate. Keep all controls out of provider requests, including P3 (manual only), P4 (hidden) and P5 (another workspace). Record IDs are local to this fixture. The manual-only twin called P2 in the separate Q01 regression R04 is P3 here.

The [offline checks](../backend/tests/TailorFolio.Mcp.IntegrationTests/OfflineFixtures.cs) validate evidence references and uncovered criteria. They exercise the [rewrite schema](../fixtures/rewrite-request-v1.schema.json) with a permitted single-field example and malformed variants. They run the local English parser against J1 through J3 and use fixture judgments for evidence coverage. Live ranking and external providers are separate checks.

To review a saved job, use the owner session and antiforgery header with `POST /v1/workspaces/{workspace}/context/jobs/{id}/requirements`. Send `{"descriptionVersion":3}` for local interpretation of job revision 3. To bypass parsing, submit the entire reviewed list, for example `{"descriptionVersion":3,"criteria":[{"topic":"access management","priority":"Required","setting":"HandsOn"}]}`. A stale revision returns 412. An empty manual list or missing description for parsing returns 422.

The response is a read-only review. Criterion IDs are local to that review. Inspect ambiguous suggestions before using them as hard conditions. An unassessed criterion has unknown coverage until eligible evidence has been checked. No job text is sent externally, and the review cannot publish or change a draft.

For the implemented catalog, run `scripts/verify.sh backend-quality` followed by `scripts/verify.sh backend-tests`. The MCP integration suite uses the SDK to discover the read-only tool, call it and validate its structured response against the advertised output schema. It uses disposable PostgreSQL and local test credentials.

### Tailoring review (W09)

Open **Tailoring** on a saved resume linked to a job. Interpret the job description or add requirements
manually. Confirm ambiguous requirements, set their priority and evidence setting, and choose whether to
include related evidence. **Find evidence** searches using the saved resume preferences and shows the
reason and credential status for eligible matches.

Select a resume field and request a suggestion. Compare its previous and proposed wording before accepting
or rejecting it. Locked and restricted fields are skipped. Accepting one suggestion saves only that
field and advances the resume version. For another pending suggestion, reject it or generate a fresh
one for the newer version. Use **Undo decision** while an accepted version is current to restore its prior
wording.

### Private wording proposals (I05)

Use the owner session and the same CSRF header as draft commands. Submit one suggestion to
`POST /v1/workspaces/{workspace}/resumes/{draft}/suggestions` with a fresh request ID, the draft-local item,
its field key and the rewrite intent. The draft needs a linked job. The local deterministic provider supports
concise English phrasing when it can keep the original action and details. Unsupported requests return
`INSUFFICIENT_SOURCE`.

Save the returned proposal ID to reopen its comparison at `GET .../suggestions/{proposal}`.
Send `accept`, `reject` or `undo` to `POST .../suggestions/{proposal}/decision` with a fresh request ID and
the current draft version. An identical retry returns the earlier outcome. Acceptance updates only the target
replacement and advances the draft version. Undo restores the previous replacement if the applied draft version is
still current. Rejecting and undoing a rejection leave the draft version alone. A stale pending suggestion
reports that it needs refresh and withholds its text. Generate a new suggestion before accepting it.

Save accepted wording with the existing `save-option` draft command. Reuse it with `apply-option` in a fork
bound to the same record, field and source version.

## Pull requests and CI

Open a task branch against `main` and include the roadmap ID in the title. Opening a PR against `main`, reopening it or pushing another commit to it triggers one run with four parallel verification jobs. Feature branch pushes have no separate push run. A push to `main` verifies the merged commit. A new PR revision cancels obsolete runs. Run stages locally with `scripts/verify.sh STAGE`, in the order shown within each job.

| Job | Stages | Checks |
|---|---|---|
| Backend | `backend-quality`, `backend-tests` | Evidence checks, locked restore, architecture, analyzers, build and formatting, xUnit, migrations, API and MCP. CI also runs `bash deploy/publish.sh` and `bash deploy/test-package.sh` with Docker, curl, jq and OpenSSL on Linux. |
| Angular | `frontend-quality`, `frontend-tests` | Locked install, imports, ESLint and template accessibility, Prettier, strict builds, Vitest and a mobile profile save and retry check in Linux Chromium (libnss3 and libexpat1) |
| Isolated print staging | `print`, `components` | Locked browser and fonts, two-page Unicode extraction, component styles, pixel comparison, reading order and keyboard focus |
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

For pre-reset databases follow [baseline adoption](../deploy/README.md#baseline-adoption) first. Every deployment on main applies pending EF Core migrations and seeds [API privileges](../deploy/api-access.sql) before restarting the host. Review EF migrations and privileged grants before merging. Update grants when access changes. For server setup, GitHub Actions configuration, health checks and rollback, follow the [Linux deployment guide](../deploy/README.md).

## Project references

- [Product requirements](01-PRODUCT.md) describe the planned workflows and release criteria.
- [Architecture](02-ARCHITECTURE.md) covers data ownership, storage and recovery.
- [Resume engine](03-RESUME-ENGINE.md) defines how content, layout and rendering work together.
- [Integrations](04-INTEGRATIONS.md) covers matching, MCP, sharing and analytics.
- [Roadmap](05-ROADMAP.md) defines task order and engineering rules. Its ASP.NET Core and Angular stack supersedes the original architecture proposal.

## Account API

The API applies both catalog and account migrations. Use HTTPS or localhost for the Secure application cookie. A personal workspace is created on registration. Full account creation, recovery and management screens remain W02 work.

1. Use a cookie jar. GET `/v1/auth/csrf` and send the returned `token` as `X-CSRF-TOKEN` on unsafe browser requests. Refresh it after login and logout.
2. POST JSON with `email` and `password` to `/v1/auth/register`. In Development without an SMTP host, read the latest message in the private `.tailorfolio-inbox` directory in your home folder. Never attach these files to reports.
3. POST `email` and `code` to `/v1/auth/verify-email`. POST credentials to `/v1/auth/login`. GET `/v1/auth/session` for the current user and roles and `/v1/workspaces/current` for the workspace ID and policy version. POST `/v1/auth/logout` to revoke the session. Sessions expire after eight hours.
4. POST `email` to `/v1/auth/forgot-password` for a generic acknowledgment. Unverified accounts receive another verification code. For verified accounts POST `email`, `code` and the new `password` to `/v1/auth/reset-password`. Codes expire after an hour. Reset invalidates prior sessions.
5. Admins can GET `/v1/admin/users` and PUT or DELETE `/v1/admin/users/{id}/roles/{role}` for User or Admin. Changes are checked on every request. MCP authentication remains separate.

## Recover a workspace change

After login with the User role, GET `/v1/workspaces/{workspace}/print-defaults` using the ID from the current workspace. The initial version is 0. POST to the same URL with the refreshed CSRF header and a fresh, nonempty UUID for each intent.

```json
{
  "key": "35071dc5-bbf5-4339-9892-b27ac33a11a5",
  "expectedVersion": 0,
  "changes": [
    {"field": "paper", "value": "letter"},
    {"field": "orientation", "value": "landscape"}
  ]
}
```

A batch contains 1 to 32 ordered changes. Paper accepts a4 or letter and orientation accepts portrait or landscape. Whitespace around names and values and casing are ignored. One transaction advances the version once. The receipt returns an operation ID, workspace ID and committed version. GET `/v1/operations/{id}` to recover that reference. If the response was lost before the ID arrived, repeat the original POST including its original version and key. The server retains receipts until the workspace is deleted.

Keep local edits on rejection. For 412 VERSION_MISMATCH or 428 VERSION_REQUIRED reload and reconcile before submitting a new intent. For 409 KEY_REUSED check the earlier intent and use a fresh key for a different change. For 422 INVALID_CHANGE correct the key or batch. A missing or inaccessible operation returns 404. The editor does not consume these defaults yet.

The worker's Processor.RunOnceAsync takes a trusted owner scope and a processor callback. It dispatches committed events, claims one lease and accepts only an opaque output ID. Leases last two minutes. Failure retries after two then four seconds. After three attempts, failure or expiry is terminal. See the [Q04 installation](../deploy/README.md#install-the-private-queue-worker-q04) for the separate worker account, timer, private object directory and monitoring. The API cannot update work items. Test with `scripts/verify.sh backend-tests`. Aspire needs direct loopback access including IPv6. The B02 pool remains limited to one connection and concurrency cases open independent connections.

### Save and reopen a profile (B04, W04)

Use the scoped `IProfiles` application service with the authenticated web owner. The editor follows the next cursor with the after query parameter and checks the owner and workspace before displaying any pages. Save profile writes changed records individually, parents first. Confirmed writes remain saved if a later entry fails. The workspace owns one master profile. Use a separate GUID for each record and achievement, even when two entries have the same text. Keep the record kind and parent stable. Each save supplies the complete editor field set, expected version (zero for creation) and a fresh request ID. Preserve that request ID on retry. Replaying an identical save returns the original version. A changed retry returns KEY_REUSED. Reload before resolving VERSION_MISMATCH.

Omit unknown values. Dates retain YYYY, YYYY-MM or YYYY-MM-DD precision. Use ongoing=true for an open range and nonExpiring=true for an explicitly perpetual credential. Keep private notes and evidence separate from selectable links. Custom keys start with custom. and keep their identity when their label changes. Only custom fields accept a user-declared descriptive flag.

Read up to 50 current entries at a time using the last ID as the next cursor. Editor includes incomplete and private entries. Selection returns eligible fields. AssistedMatching also excludes manual-only fields, records and children of manual-only records. These are owner views. Never accept the view or owner from an untrusted client. Never save a filtered projection as a replacement. RevisionAsync is for owner history only. Resolve a field's exact source with ProfileEntry.Source before creating a draft binding.

Run `scripts/verify.sh backend-tests` for date precision, role revocation, competing saves, two-account isolation, migration rollback, private field filtering and the twelve-achievement scenario.

### Applications and matching context (B05, W05)

Use the scoped [IMatchingContext](../backend/src/TailorFolio.Application/Matching/IMatchingContext.cs) with the authenticated web owner. The editor uses the owner session and antiforgery checks under `/v1/workspaces/{workspace}/context`. Job summaries page by ID in groups of 50 and omit the description. Read the job by ID for its private text. Keep the same job ID across forks. The effective exclusion list combines the latest workspace exclusions with that job's exclusions. A missing or unauthorized job returns null and must stop matching.

Save evidence separately for each profile record. A project can reference several employment records. An achievement or contribution can reference roles and projects without duplicating the underlying record. These references do not confer matching permission. Check field visibility and manual-only rules separately.

For a bulk vocabulary edit, load the current vocabulary, preserve stable IDs and submit the complete proposed vocabulary to PreviewAsync. Use only entered or confirmed associations. A merge keeps one term and redirects the removed term's associations, resolving duplicates once. Names and aliases must be unique across the vocabulary after whitespace, Unicode and case normalization. Present the distinct affected record IDs for review. If the preview version differs from the loaded version, reload and rebuild the proposal. Use ApplyAsync with the reviewed version and a new request ID. Reuse that ID only for an identical retry.

PreviewUndoAsync compares the current vocabulary with its immediate predecessor. UndoAsync restores that predecessor as a new version. A stale version cannot undo a later edit. Job descriptions, evidence settings and profile facts have independent histories. Run `scripts/verify.sh backend-quality` and `scripts/verify.sh backend-tests` to exercise the PostgreSQL races, isolation and reversal.

In the signed-in editor, open **Create a resume**. Use synthetic data on shared accounts. **Save private job** stores the label, application date, role, company, job description and job-specific exclusions. **Create draft** saves the job if needed, then records the selected versions and fields in a private resume. Each selected record appears independently in the content preview.

Check two independent achievements, a project and a role. Set the fields to Eligible and save the profile before linking evidence. Link one achievement to both the project and role. Preview a tag across multiple records and verify the affected count before applying. Search by alias, untagged text and evidence setting. Change a private note and verify identical counts. Uncheck one bullet, create a draft and inspect the content preview for omitted text, notes, tags and job instructions. Reopen the saved job and undo the tag change. Run `scripts/verify.sh frontend-tests` for automated picker checks.

### MCP grant enforcement (I03)

The API acts as an MCP resource server. The [local OpenIddict issuer](#mcp-authorization-and-consent-i07b) can run in the same process. For an external authority leave `Mcp__LocalIssuer=false` and set `Mcp__Issuer` and `Mcp__Resource` to the trusted HTTPS issuer and exact resource. Missing settings disable bearer access and new approvals. Keep secrets and tokens out of source control.

The issuer must authenticate the user and client and bind the grant from a trusted server-side consent record. Never copy bindings from client parameters. Issue an expiring `at+jwt` access token with one audience, the Identity user ID as `sub`, registered `client_id`, `workspace_id`, `grant_id`, `grant_version` and a space-delimited `scope`. Do not reuse another issuer's subject identifiers. The API validates signature, issuer, audience, token type and lifetime. Identity membership, account status, workspace ownership, grant version, client, expiry and individual permissions are checked independently. The MCP endpoint requires a live grant for a registered action. See [MCP discovery and tailoring](#mcp-discovery-and-tailoring-i06a) for the exposed actions and their scope.

Use an authenticated owner session with the User role. The shared editor cannot consent. List grants with `GET /v1/workspaces/{workspace}/grants`. Approve with POST on that route using the owner antiforgery header, a fresh random GUID as `requestId`, the registered `client`, an explicit future `expires` timestamp and a `permissions` array. For catalog access use `[{"action":"list_components"}]`. The request ID doubles as the workspace-local grant ID. Reuse it only for identical retries. Revoke with `DELETE /v1/workspaces/{workspace}/grants/{id}` and the antiforgery header. Revocation advances the version once and retains the revocation time. It cannot recall information already sent to another system.

For new tools, resolve each action, purpose, resource, field, current lock and eligibility on the server. Use `FilterAsync` before exposing handles or counts and recheck when retrieving late or cached output. Evidence checks require the exact application, record and field. Use `ExecuteAsync` for atomic local work with the same scoped context and transaction. Write callbacks must check current object versions and locks under the owner lock. Never perform network calls inside them. Reviewed actions require a specific operation key and SHA-256 digest of the complete intent, with a maximum ten-minute grant. Product-specific review flows and delivery replay belong to later tasks. Client claims cannot confer approval or unlock authority.

Local verification uses a fresh signing key, isolated issuer metadata, the SDK and PostgreSQL. Run `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests` and `scripts/verify.sh security`. I07.c still needs live client and provider trials. JWT validation uses Microsoft.AspNetCore.Authentication.JwtBearer 11.0.1. Microsoft.Bcl.Cryptography 11.0.1 is pinned directly because the transitive 10.0.2 release triggered NU1903 (GHSA-jhxf-6qff-p2jg).

### MCP discovery and tailoring (I06.a)

The SDK endpoint uses stateless Streamable HTTP with [protocol negotiation](#mcp-client-compatibility-i07a). The bearer
challenge points to `/.well-known/oauth-protected-resource/mcp` on the configured resource host.
That document advertises the exact configured resource, issuer and supported scopes.

- `catalog.read` with `list_components` consent exposes the list tool and
  `tailorfolio://catalog/components`. Append the component ID and exact listed version to read one
  entry. Custom components are scoped to the caller's workspace.
- `evidence.search` with `search_evidence` consent exposes the search tool and
  `review_missing_evidence` prompt. Search uses reviewed criteria and a current application version.
  Each field requires consent for that exact application, record and key.
- `proposals.create` with `tailor_resume` consent exposes single-field proposal generation. Supply
  the same request ID for an identical retry. The receipt identifies a private suggestion and
  contains its permitted wording for review. Final wording decisions stay in the owner editor.

The SDK integration suite uses a disposable database and a local signing fixture. Use
`dotnet test tests/TailorFolio.Mcp.IntegrationTests --no-build` from `backend/` after building.
For local authorization server coverage see [I07.b](#mcp-authorization-and-consent-i07b).

### Delegated private drafts (I06.b)

`create_resume` requires `drafts.create` and `{ "action": "create_resume", "resource": "<job id>" }`.
Submit a `request` containing a fresh `requestId`, `application`, `expectedApplicationVersion`, `title`
and versioned `selections`. Each selection names a master record, its current version and exact fields
granted for `search_evidence` on that application. Creation takes the owner lock, rechecks current
eligibility, and saves the private draft, audit entry and receipt together. Use the same request ID
and payload for a retry.

`get_resume` requires `drafts.read` and explicit consent for the draft ID. To authorize reads of
drafts created or forked under this grant for a job, use `{ "action": "get_resume", "resource": "<job id>",
"application": "<job id>" }`. Reads include only currently permitted bound master wording and flag
source corrections for owner review. Private draft-only wording is kept in the editor.

`get_operation` requires `operations.read`, the original grant, and consent for the operation ID or
for the job using the same `resource` and `application` pattern. The operation receipt is opaque
unless the caller has draft read access. A downgrade removes delegated receipt linkage while
preserving the private drafts.

### Delegated arrangement and design (I06.c)

- `fork_resume` uses `drafts.create` and exact `fork_resume` and `get_resume` consent
  for the parent. Pass `parent` and a `request` containing `requestId`, `title` and
  `expectedVersion`. The source bindings must be current, visible and granted for the
  application. A saved parent design additionally requires catalog and design read consent.
  The private fork preserves locks and uses new item and placement handles.
- `edit_resume` uses `drafts.arrange`, `get_resume` consent and separate arrangement
  consent. Grant `edit_resume` for the draft with a field of `<item id>/<field key>`
  for each affected field. For drafts created or forked under the same grant, an application
  descriptor can use `resource` and `application` set to the job ID and `field` set to
  `arrange`. Pass `draft` and a `request` containing `requestId`, `expectedVersion`, and
  `itemOrder`, `component` or both. Supply every item ID for a reorder. Saved designs
  also reorder sibling placements within their existing slot.
- Include catalog and design read consent when editing a saved design or selecting a
  component. For a pin, pass `component` with `item`, the catalog ID in `component`,
  and the exact `version`. Include `placement` to select a specific saved placement
  when one item has multiple placements. The shared design resolver checks placement
  compatibility. A failed command rolls back the entire edit.
- `get_resume_design` and `validate_resume` each use `drafts.read` and their own
  action consent, plus draft and catalog read access. The design read returns saved
  placement handles and pinned versions. Validation checks the current design against
  the shared structural and component rules. Print pagination is verified by the output suite.

Retries use the original request ID and payload. The draft, design, audit and receipt
commit in one transaction.

### MCP client compatibility (I07.a)

Clients can use HTTPS `/mcp` or `/mcp/` without a redirect. Both use the same configured
`Mcp__Resource` audience. Keep the exact audience in issued tokens. With an issuer configured,
both paths advertise the same HTTPS metadata URL. The metadata endpoint also accepts a final
slash. Without a configured issuer or resource, the endpoint returns a plain bearer challenge
and discovery returns HTTP 503.

Leave the server protocol version unset so the
official SDK negotiates the revision. Pin revisions in tests to catch an accidental downgrade.
The transport stays stateless. Every request requires a bearer token and an effective live grant.

| Client request | Local verification |
|---|---|
| Automatic selection or `2026-07-28` | The SDK uses `server/discover` and per-request metadata. Check the negotiated revision, list tools, call `list_components` and revoke access. |
| `2025-11-25`, `2025-06-18` or `2025-03-26` | The SDK uses `initialize` over Streamable HTTP. Repeat the catalog and revocation checks. |
| `2026-07-28` or `2025-11-25` | Create one private draft, retry with the same request ID, recover its receipt, deny unapproved reads and block recovery after revocation. |

The external authority test uses a synthetic issuer, a registered test client and a local signing key. The SDK
follows the API's bearer challenge and protected resource metadata, requests catalog access with
S256 PKCE and refreshes the token when its cache lifetime expires. Revoking the grant then
blocks the refreshed token. The test intercepts issuer traffic in memory.
It requires no account, client secret or network connection to an external issuer.

### MCP authorization and consent (I07.b)

The API hosts OpenIddict 7.10.1 with the existing Identity account database. Enable the issuer with
`Mcp__LocalIssuer=true`, set `Mcp__Issuer` to the public HTTPS origin including the final slash,
`Mcp__Resource` to that origin followed by `mcp`, and `Mcp__KeyDirectory` to a private absolute
directory outside the release. See [deployment](../deploy/README.md#i03-client-grants).

1. Start with either MCP URL. The bearer challenge points to the canonical protected resource
   document. Clients can also use `/.well-known/oauth-protected-resource`. The authorization server
   publishes `/.well-known/oauth-authorization-server`, `/.well-known/openid-configuration` and `/oauth/jwks`.
2. Register at `POST /oauth/register` with one approved callback in `redirect_uris`,
   `response_types=["code"]`, `grant_types=["authorization_code","refresh_token"]` and
   `token_endpoint_auth_method` set to `none`, `client_secret_basic` or `client_secret_post`.
   Web callbacks require HTTPS. MCP Inspector on the same computer can register exactly
   `http://127.0.0.1:6274/oauth/callback` with `application_type=native` and
   `token_endpoint_auth_method=none`. Start Inspector yourself before approving its local callback.
   The JSON endpoint is limited to 30 registrations per minute on this host. Confidential clients
   receive their secret once. Store the returned client credentials securely and reuse them.
3. Send the browser to `/oauth/authorize` with the registered client ID, redirect URI, state,
   code response type, S256 challenge, resource and requested scopes. Use `catalog.read` for
   the first trial. Include `offline_access` for refresh. The user signs in with their verified
   TailorFolio account and explicitly selects one workspace and permission set. Denial returns
   `access_denied`. The browser sends the authorization code and issuer to the callback.
4. The catalog option creates a 30-day grant for component listing on first approval. Reconnecting
   to the same workspace with the same account, issuer and client reuses the active catalog-only
   grant with the latest expiry. Consent still requires approval and preserves that expiry. Older
   grants remain individually revocable at `/oauth/connections`. For other actions, use the
   [owner grant API](#mcp-grant-enforcement-i03) with the registered client ID and exact resources
   and fields, then reopen consent. Only the intersection with the requested scopes is offered.
   A broad scope request does not add draft or evidence access.
5. Exchange the code and verifier at `/oauth/token` within two minutes. Access tokens last at
   most ten minutes. Keep the new refresh token after every refresh. Neither token extends the
   workspace grant. Use `/oauth/revoke` to revoke a token or `/oauth/connections` in the owner's
   browser to revoke the entire workspace grant. Revocation prevents further MCP use and refresh.

Run `dotnet test tests/TailorFolio.Mcp.IntegrationTests --filter FullyQualifiedName~AuthorizationTests`
from `backend/` for end-to-end checks with the official client, separate browser cookies, real
OpenIddict endpoints, a temporary key directory and disposable PostgreSQL.

### Live client checks (I07.c)

For a live trial, follow the [deployment instructions](../deploy/README.md#i03-client-grants)
and use a synthetic workspace. Configure the exact registered callback and grant only the
required actions. Start with `catalog.read`. Verify that a second workspace is hidden, reconnect
after token expiry and confirm revocation blocks the next call. Exercise draft changes under a
separate approved grant. Record the client build, surface, negotiated revision, actions and status
codes. Omit credentials, authorization URLs, resume contents and raw payloads.

- [ChatGPT web](https://developers.openai.com/api/docs/guides/custom-mcp-server) uses a custom MCP plugin. Select OAuth and dynamic client registration (DCR). See [authentication](https://developers.openai.com/apps-sdk/build/auth/). Test the [desktop MCP configuration](https://learn.chatgpt.com/docs/extend/mcp) separately.
- [Claude web and desktop](https://claude.com/docs/connectors/building) use a remote connector. Select automatic registration (DCR). Check both discovery and [initialization fallback](https://claude.com/docs/connectors/building/elicitation).
- [Gemini web](https://support.google.com/gemini/answer/17209137?hl=en) requires an eligible account with custom Connected Apps. Configure its exact [OAuth callback](https://developers.google.com/connected-apps/mcp/oauth). A Gemini CLI result does not establish native desktop support.

### Integration safety checks (Q07)

The proposal deadline is 15 seconds. Rewriters must observe the request token while
awaiting their provider. During delegated generation the host checks the committed
grant and user authorization every second with a separate database scope. Revocation
or role removal cancels the provider, and storage independently rechecks authorization
and source versions. A provider timeout returns HTTP 504 in the owner API and
`PROVIDER_TIMEOUT` in MCP. The same request can be retried after a timeout.

Run `scripts/verify.sh backend-quality` and `scripts/verify.sh backend-tests`. The SDK
suite uses a local provider double to verify the exact approved master field, denied
dispatch without scope, cancellation and the absence of stored proposals. It compares
both owners' same-name component lists and the editor catalog query. The API integration
suite checks timeout responses and logs for synthetic secret markers, and private
preview responses for direct destinations and the absence of a distribution.

The real provider and client trial is tracked in I07. Delivery-specific permission cases
in R02 depend on the separate I08 delivery tools.

### Authorized evidence search (I04)

Use an owner session and antiforgery header to POST to `/v1/workspaces/{workspace}/context/jobs/{id}/evidence/search`. Send the current job version and reviewed criteria. For example, an untagged project describing PostgreSQL is searchable through the approved Postgres alias.

```json
{
  "descriptionVersion": 1,
  "criteria": [{"topic": "Postgres", "priority": "Required", "setting": "HandsOn"}],
  "filters": {"strict": false, "any": [], "all": [], "excluded": [], "includeRelated": true}
}
```

The three tag lists take term IDs. Exclusions always win. Strict mode requires every all-term and at least one any-term when supplied. Otherwise, positive tags improve ordering. Optional `kinds` filters record types and `lastYears` uses the job date. A tag alone gives related evidence. Reviewed phrases and approved aliases match complete terms in one eligible field. This local search does not infer synonyms or combine separate claims. Each criterion reports coverage, ordered record IDs, matching field keys, reasons and applicable credential validity. Missing evidence yields an empty list. No field values or notes are returned.

The delegated application operation requires live `evidence.search` scope and individual `search_evidence` permissions for the application, record and field. Grant `tags` for vocabulary matching and `setting` for the evidence setting separately on each permitted record. Grant credential date fields explicitly for validity checks. Changing permissions, profile visibility or application exclusions takes effect on the next search. Searches are uncached. The [draft search endpoint](#draft-edits-and-source-review-b07) also applies fork preferences. The MCP adapter follows in I06.

Run `scripts/verify.sh backend-quality` and `scripts/verify.sh backend-tests`. Ranking tests use the P1, A3 and C1 examples from integration-v1 with reviewed aliases for deployment tooling and cross-team collaboration. PostgreSQL tests compare results before and after a private note edit and exercise permission changes.

### Independent drafts (B06)

The private owner API uses `/v1/workspaces/{workspace}/resumes`. Sign in with the User role and send the antiforgery header for writes.

- POST to the collection with `requestId`, `title`, optional `application`, `selections` and `originalText`. Supply `expectedApplicationVersion` to pin the job revision that was reviewed. Each selection supplies a master `record` ID, its current `version` and the exact `fields` to accept. Put draft-only paragraphs in the `originalText` array. An empty selection and original text array create a blank draft.
- GET the collection to list drafts, with optional `after` and a returned `next` cursor. GET `/{id}` for the ordered snapshot and its accepted versions.
- POST `/{id}/fork` with a new `requestId`, `title` and `expectedVersion`. A fork copies accepted master references and original text into new item IDs. Use the same request ID and identical input when retrying a write.
- GET `/{id}/compare/{other}` for added, removed or changed fields and both draft summaries. A source correction creates a new profile version without changing existing drafts.

An accepted field resolves directly to its exact master key and revision. Only eligible fields may enter a draft from the profile. Original text has no master reference. A stale source or fork version returns 412. Reusing a request ID with different input returns 409. SQL workspace keys and forced row policies protect draft data. The API role can insert drafts and update only the columns needed for [draft edits](#draft-edits-and-source-review-b07). The [fork editor](#fork-editor-w06) uses these routes.

Run `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests` and `bash deploy/test-package.sh` after publishing the backend package. An application rollback can retain the additive schema. Downgrading past the IndependentDrafts migration deletes saved drafts and their fields.

### Draft edits and source review (B07)

POST to `/v1/workspaces/{workspace}/resumes/{id}/commands` with `requestId`, `expectedVersion` and an ordered `commands` array. Each command has an `action`, the draft-local `item` ID and the field `key`. The batch either commits one new draft version and its retry receipt or leaves the draft untouched. Retry a lost response with the same request ID and payload to recover the saved version. A new edit with a stale version returns 412. Reload and review the latest draft before resubmitting.

- `replace` takes owner-authored `text` for a descriptive field or an original draft field. `reset` removes only its replacement. Drafts and custom component slots share the [wording rules](../backend/src/TailorFolio.Domain/Profiles/ProfileRules.cs). Owners can tailor award significance and publication citation text. Replacing an awarding body, publisher or author list rejects the entire batch with 422.
- `hide`, `show`, `lock` and `unlock` change one field. The owner can deliberately edit locked wording. Forks copy all four field states.
- `save-option` takes a new `option` ID and a name in `text`. It copies the current replacement for the exact accepted master field and version. GET `/{id}/items/{item}/options?key={key}` to list options for that field. `apply-option` takes the option ID and copies its text. A source version change prevents reuse until the owner reviews the source and saves a fresh option.
- When the bound text changes in the profile, the draft read includes the latest eligible text and version in `review`, alongside the accepted `baseText` and effective `text`. If the source is no longer eligible, the read marks it unavailable. `adopt-source` takes the reviewed `sourceVersion`. It adopts that version and clears the replacement while keeping visibility and lock state. Use `keep-local` with the reviewed `sourceVersion` and the text to retain or revise. Both actions require the reviewed source version to still be current.

If a field becomes protected or unavailable, the private draft keeps the previous `replacement` for owner review and uses the accepted `baseText` for `text`. Check `sourceUnavailable` and `hidden` before projecting a field into a preview. An older eligible revision cannot restore permission.

An optional `itemOrder` list moves existing draft-local items. Include each item exactly once. Related fields keep their order within the item. The order, commands, preferences and receipt commit in one transaction. An optional `preferences` object replaces the draft's `pinned`, `preferred` and `excluded` record ID lists. Use an empty command array for a preferences-only batch. POST to `/{id}/evidence/search` with reviewed criteria and the current application description version to apply those preferences. Job and draft exclusions, field eligibility and evidence status take precedence over ranking preferences. Changing a search preference does not remove existing draft content.

Run `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests` and the deployment package checks. Rolling back the application can retain the B07 schema. Downgrading past DraftEditing removes replacements, hidden flags, locks, saved options and fork preferences. Previously adopted source versions remain on draft fields.

### Fork editor (W06)

Sign in with a synthetic account. In **My resumes**, create a draft from saved profile fields and optionally include a resume-only paragraph. Reopen it after a reload. Use **Copy a draft** to create an independent resume with its own item IDs, wording, locks, order and preferences.

In one resume, tailor two descriptive fields. Hide and show one, then reset only that field from **Compare wording and reset**. Compare the saved source, current source and draft wording after editing the master in another tab. Use **Keep this wording** to retain reviewed local wording while accepting the current source version. A lock protects a field from automated changes, and the owner can still make deliberate edits.

On a narrow viewport, use **Edit fields** then **Edit content**. Move a content item with **Move up** or **Move down** using the keyboard or touch. Undo and redo the move, choose **Back to page**, save and reload. The provisional content preview follows the current item order. Authored design trees define the layout and reading order of their resolved documents.

Open the same resume in two tabs. Change the same field and a different field in the second tab, then save the first tab. On the second tab, attempt to save and choose **Load latest version**. Review the overlapping wording before choosing a version. Check that the independent edit survives, save and reopen the resume. To exercise recovery from an unconfirmed save, interrupt the response and retry the same request.

Use `scripts/verify.sh frontend-tests` for the component and mobile browser scenarios and `scripts/verify.sh backend-tests` for the PostgreSQL scenarios. W06 uses the existing draft positions and requires no schema migration. The API permission seed grants updates to the position column.

### Design persistence (B08)

Use an owner session and the antiforgery header on writes. POST to `/v1/workspaces/{workspace}/designs/{id}/versions` with a request ID, an expected version and a declarative component definition. Expected version zero creates the first version. GET the same route with the version appended to retrieve a pinned definition. HTTP catalog discovery and MCP list the latest supported custom version for each authorized workspace component.

GET `/v1/workspaces/{workspace}/resumes/{id}/design` for the active design and current draft version, or add `?version=1` to load a historical snapshot. POST a request ID, the expected draft version, and the ordered draft-local design document to save it. The server validates the tree and its field and component references, then commits the design, placement lookup, draft version and retry receipt together. Wording edits reuse the current design. Forking copies the design and remaps node, item and placement IDs, including unplaced nodes and captions.

### Design studio (W07)

Open a draft to start in Design Studio. The header contains review, undo, redo, preview refresh and save actions. Choose **Edit fields** in the section controls for detailed field editing and **Back to design** to return. On desktop, use the left panel for layouts, themes, components and selection settings. The **Structure** panel on the right lists sections and blocks. Hover over a section in the preview to reveal its drag handle, column picker and order arrows. Drop above or below another section to reorder it or switch columns. The same drag works in **Sections**, where you can also drop on an empty column. Open the three-dot menu beside a section to place or reorder it without dragging. Select text in the preview to see the containing section and edit the block. The left inspector opens **Content** with the selected field first. Edit wording and choose **Save wording** or **Discard**. Direct text bindings preview as you type. Links and composed captions refresh after saving. Protected facts are read-only. Save or undo pending design changes before editing wording. Switch to **Style** or **Component** for appearance and binding options. On phones, use **Live view** to see the selection and close properties to return to the list.

On desktop, double-click editable text or focus it and press F2 to type on the canvas. Escape ends inline typing and keeps the edit pending. Select another field to continue editing. **Save wording** and **Discard** apply to the whole batch. Click empty paper with no pending wording to open Components. The toolbar can hide either pane, zoom the canvas or open a paginated **Print preview**. **Back to edit** restores the panels.

Open **Blocks** to search the layout tree. Collapse branches with the arrows. Selecting text reveals its ancestors. Use the path above the canvas to select a parent. The tree edits only the opened resume. Choose an item to change its component or variant, set a subtree theme, or reset a local style. **Set aside** keeps the item and its placement available for later placement. Use the preview to review the current candidate and **Save design to resume** to persist it.

In **Components**, drag a saved or built-in component onto highlighted compatible text or use **Apply to**. This changes the presentation of an existing record while keeping its fields. Search by component name or choose **New component**. You can also select a record in the resume and open its **Component** tab to create a component for that record type or edit a saved version.

The component builder fills the studio. Click or drag elements onto the isolated canvas, select a block to bind fields and use **Structure** to reorder blocks. The component toolbar replaces resume navigation. Use **Preview data and zoom** to choose a record or magnification. The paginated preview fits the paper to the canvas and restores editor zoom when you return. On phones, switch between **Elements**, **Edit block** and **Layers** below the canvas. Undo and redo cover block changes. **Sample data** lets you try temporary wording. Choose a compatible placed record and **In resume** to see the component on the page. **Preview** hides the panels and paginates the contextual view. These local previews approximate formatted fields such as dates and links. Verify the resolved output after applying.

**Save component** stores the component name, record type, blocks and field bindings. Sample text and record values stay out of the component definition. Apply the saved version to a compatible record, then save the design. **Resume** returns from the builder and prompts before discarding pending changes. Archive removes the component from new selection and keeps existing placements pinned. Restoring from the library saves a new version.

In **Style**, expand Colors, Typography or Spacing and details to choose swatches, compare available fonts and weights or adjust sizes. Under **Themes** and **Page properties**, turn on **Link all margins** before changing or resetting a margin to apply the same action to all four sides.

In **Themes**, create a named set of design settings and apply a specific saved version. The resume overrides and local component properties stay separate and can reset to their inherited values. Switch drafts and apply the same named theme explicitly. Open one of those drafts in a second session and check its saved theme and local overrides.

Use **Save as new template** to capture the candidate layout. The server exports structural slots, pinned component and theme references, and style tokens. Resume wording, private captions, and draft item identities stay in the source draft. Apply the saved template to a different resume, check the candidate preview and unplaced-item list, and place the intended items before saving.

The studio uses the workspace-scoped `/v1/workspaces/{workspace}/design-studio` routes. Preview and layout planning validate the candidate against the expected draft version and the selected sources. The draft design save uses the B08 endpoint and its retry receipt. The DesignStudioLibrary migration adds immutable template and theme versions and a component archive flag. The release seeds insert and read permissions on the design library. An application rollback can retain this schema. Earlier applications do not interpret component archive flags. Reverting the migration removes library versions and archive state.

Run `scripts/verify.sh frontend-tests` for the mobile and desktop Chromium scenario. Run `scripts/verify.sh backend-tests` for workspace ownership, private template reuse, exact theme and component versions, stale saves and archive behavior. Run `deploy/publish.sh` and `deploy/test-package.sh` to check upgrades and the API role grants.

### Live preview (W08)

Choose **Edit fields** and select underlined text with a click, tap or Enter. Choose **More field options** to focus the inspector for that draft field. A diagnostic with a field target can open the inspector even when the resolver omits the field from the document. Diagnostics without a field target explain what needs review in the design studio.

Type in the inspector to update the provisional content preview. Save to see the edits in the resolved layout. In the design studio, a layout or theme change refreshes the candidate preview automatically. While it refreshes, the preview labels the previous result as provisional and keeps the design controls active.

Run `scripts/verify.sh frontend-tests` for exact field selection, stale-version recovery, keyboard and touch operation, scroll retention, narrow viewport reflow and live theme preview. The Chromium fixtures emulate mobile and a 320 CSS pixel viewport for the reflow expected at 200% zoom on a 640 CSS pixel window. The fork check increases the text spacing of the save status, then verifies that the scroll and wording field position stay steady after typing.

### Manual isolation gate (Q06)

The gate uses the synthetic Mira, F1 and F2 journey from `fixtures/evidence-v1.json` and the real owner API over disposable PostgreSQL. Run `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests`, `scripts/verify.sh frontend-quality`, `scripts/verify.sh frontend-tests` and `scripts/verify.sh components`.

| Check | Evidence |
|---|---|
| One source per field (R01, T02, T13) | `Drafts.ManualIsolationKeepsForksBoundToTheirAcceptedSourcesThroughCorrectionAndRetry` checks the F1 copy's direct summary v4 binding, independent F2 wording, certificate hide and show, the achievement correction from 28 to 26 percent, stale options and adoption of summary v5. Retrying a save returns the same result and keeps the summary lock. `BoundFieldTests` rejects combined and mismatched source fields. |
| Wording and protected facts (T12) | `Drafts.ManualWordingIsIsolatedAndMixedFactChangesAreAtomic` pairs an allowed wording change with a forbidden fact change across the PR-19 groups, including declared custom fields. It compares the master and sibling after replacing, hiding, showing and resetting the first fork. |
| Manual editor (W06, W08) | `fork-editor.spec.ts` exercises comparison, keeping local wording at v5 and resetting only the summary through the inspector. `check-fork.mjs` checks keyboard inspection, saved order and reopening in Chromium. |
| Durable design (R03, T04) | `ThemeTests` checks local override inheritance and reset. `TemplateCompilerTests` and `DesignPersistence` verify portable templates, unplaced items and saved captions across forks. |
| Evidence scope (R04, T11) | `Drafts.SearchUsesPreferencesFromOnlyTheRequestedForkAfterEligibility` checks different preferences in two forks, job exclusions, and a source switching to manual-only. An existing manual placement remains visible to its owner. The document preview check verifies that the manual-only field is absent from the recipient projection. |

Provider proposals, restoration of issued revisions and end-to-end publication evidence are covered by their later roadmap tasks. This gate runs before a provider connection is required.

### Paper layout and measurement (E07)

Open a draft and choose **Print preview**. On phones, choose **Live view** first. The private preview uses the document's A4 or US Letter geometry, orientation, margins and reserved space. It keeps the configured column widths on narrow screens and shows text without field inspection controls. Select **Back to edit** to return to the canvas.

The paper surface loads the self-hosted Noto Sans and Noto Serif variable faces, with Noto Sans Devanagari and Noto Sans Telugu in the fallback stacks. All four `@fontsource-variable` packages are pinned to `6.0.0` with OFL 1.1 license notices in the editor build. The CLI install used `npm install --save-dev --save-exact --no-audit --ignore-scripts` with the four explicit versions.

The shared renderer's `measure()` method waits for shaped fonts and decoded images. It returns paper geometry in millimeters and fresh fragment and text rectangles in CSS pixels, keyed by opaque handles. The Chromium check uses `printFontFindings` to inspect the faces that supplied glyphs. An approved fallback produces `FONT_SUBSTITUTION`. A font outside the approved set produces `TEXT_UNRENDERABLE` at the affected fragment.

Run `scripts/verify.sh frontend-tests` to exercise the private paper toggle and the responsive editor. Run `scripts/verify.sh print` and `scripts/verify.sh components` for the pinned Chromium checks. The component fixture reuses the mixed-script `print-v1` text with a serif primary face, a weighted column layout, margins and header and footer reserves. It checks actual fallback fonts, embedded Unicode-mapped faces, extracted text, exact A4 and Letter dimensions and rewrapping at a narrower column width. A separate fixture keeps an unsupported character visible for diagnosis and identifies its fragment.

### Pagination (E08)

Open a saved resume and select **Edit fields**, then **Full page**. The editor shows the measured page count. Select **One-page goal** to show spacing and content suggestions when the layout needs more pages. The goal applies to the current private preview. It does not change the draft or its paper settings.

The shared renderer fills physical pages using the available body space. It keeps section headings with their first entry, moves records that fit intact on a fresh page and breaks oversized records between bullets or at shaped line boundaries. Continued bullets keep one marker and retain consecutive grapheme ranges. Sequential columns fill in reading order at each column's width. A sidebar starts after the preceding region's final content. When a block cannot fit, the preview reports the affected fragment and withholds the partial pages. Explicit page boundaries and empty pages are handled before the paper plan is shown.

Run `scripts/verify.sh components` for the A4 and Letter page counts, meaningful starts, mixed-script bullet breaks, exact PDF text order across columns, explicit boundaries and the oversized-block negative case. Run `scripts/verify.sh frontend-tests` for the private preview and editor workflow. E09 owns approved PDF generation.

### Private resume revisions (B09)

Use `POST /v1/workspaces/{workspace}/resumes/{id}/revisions/review` with the owner session, anti-forgery token and an empty JSON object to review the saved design and recipient document. Supply `approvedManual` with draft item IDs and field keys to include specific eligible manual-only fields. The review returns diagnostics and an approval value when the document can be frozen. Fix changed or unavailable sources, invalid links and missing required data before requesting a fresh review.

Post a request ID, the expected draft and design versions, the approval and the same manual-only selections to the revision collection. The server resolves the output under the same PostgreSQL owner lock used by corrections and draft edits. An identical retry returns the saved revision. Read history from the collection with the optional `before` revision number. Read the renderer input at `{revision}/recipient` under the owner session. The revision preserves semantic content, resolved page and font settings and logical destinations. Browser pagination and files are handled in E09.

Post a request ID and title to `{revision}/restore` to copy the preserved bindings, wording, captions, locks, preferences and historical layout into a separate draft with new item and placement IDs. If a bound field has lost eligibility, restore reports the unavailable source. Corrected eligible values surface for review in the new draft. The owner can inspect the affected revisions at `GET /v1/workspaces/{workspace}/profile/{record}/revision-impact`, with optional `after` pagination by revision ID.

Run `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests` and the packaged deployment checks. The revision migration is additive. Rolling back the application can retain the schema. Downgrading the migration removes revision history, source impact data and the starting revision pointer on restored drafts.

### Unmeasured web distributions (B10)

Send an authenticated `POST /v1/workspaces/{workspace}/distributions` with `requestId`, `revision` and a future UTC `expiresAt`. Use the anti-forgery header for the owner request. Retrying the same request ID with the same revision and expiry returns the existing distribution. Use a new request ID to issue another link.

The returned `sharePath` is a bearer capability. Anyone with the URL can read the approved recipient bundle until it expires or the owner withdraws it. The recipient endpoint returns JSON and disables caching, indexing and referrer disclosure. The approved bundle uses existing direct destinations. The hosted viewer, PDF artifacts and measurement have separate roadmap tasks.

List shares with `GET /v1/workspaces/{workspace}/distributions?revision={revision}`. Pages contain up to 50 rows by descending expiry then ascending ID. Pass the last ID as `after` with the same revision. An unknown or unrelated cursor returns 404.

Withdraw one share with `DELETE /v1/workspaces/{workspace}/distributions/{id}`. A repeated withdrawal returns the original withdrawal timestamp. Other shares for the same revision retain their own access settings. The migration adds a share table. Rolling back the application can retain it, while downgrading the migration removes issued share references.

### Preview and restore a component upgrade (E10)

Post `{}` to `{revision}/restore-preview` with the owner session and anti-forgery token. The response lists component versions and any added link node by historical node ID. For an unavailable dependency, `issue` identifies the affected node and its pinned version where available. To preview a supported version of the same component, send `repairs` with entries such as `{"node":"project","version":1}`. Use `upgradeComponents: false` to preview only the requested repairs.

Pass the reviewed `repairs` and `upgradeComponents` choices to `{revision}/restore` along with a request ID and title. The server rechecks permissions and the design before creating the copy. Restore defaults to its original pinned-version behavior when the upgrade flag is omitted. Open the returned draft in Design Studio to review its rendered output. The existing revision remains available through `{revision}/recipient` under the owner's session.

Project version 2 can retain an explicit link node in the original field's reading position. The upgrade uses the revision's frozen field selection and keeps the destination, placement captions, visibility and locks. Existing link nodes are carried over. The built-in creation palette continues to use version 1. Applying a template can carry the explicit node into either project version.

### Document previews (E06)

Use `GET /v1/workspaces/{workspace}/resumes/{id}/design/preview` with the owner session for the current draft and design versions, the visible owner preview, and private repair and field-inspection details. Append `/recipient` for just the recipient-safe document and its separate logical destination inventory. Both routes require a workspace member session, including when previewing recipient output.

The server uses each field's accepted version and rechecks current eligibility. Hidden or revoked text, matching context and private notes stay out of previews. Manual-only content stays in the owner view unless a trusted delivery caller separately authorizes specific fields. The recipient projection exposes output handles and eligible destinations. The owner keeps the mapping to source fields and placement slots.

### Component catalog (E02)

`GET /v1/designs?kind=component` and MCP's `list_components` share one catalog. E02 introduced seven primitive and small combination keys at version 1. `BuiltInCatalog` adds six rows alongside the existing heading. Downgrading this migration removes the six new rows.

`CustomComponentDefinition.Read` validates version 1 recipes with an ordered list of up to 32 trusted blocks. Each slot maps to one standard field on the chosen record kind. An editable slot must use a field that already permits draft wording. Unknown properties, unsupported blocks and additional sources invalidate the recipe.

```json
{
  "schemaVersion": 1,
  "name": "Project highlight",
  "recordKind": "project",
  "blocks": [
    { "id": "heading", "version": 1, "slots": { "text": { "field": "name" } } },
    { "id": "text", "version": 1, "slots": { "text": { "field": "overview", "editable": true } } },
    { "id": "link", "version": 1, "slots": { "destination": { "field": "links" } } }
  ]
}
```

The renderer takes values already resolved for the current audience. Resolve a link binding to one approved destination before rendering. Custom definition storage and authoring follow in B08 and W07.

Verify with `scripts/verify.sh backend-quality`, `scripts/verify.sh backend-tests`, `scripts/verify.sh frontend-quality`, `scripts/verify.sh frontend-tests` and `scripts/verify.sh print`.

### Record components (E03)

`RecordComponentCatalog` adds one version 1 registration per profile record kind. For example, `project-record` and `education-record` are discoverable through the existing catalog. Downgrading this migration removes the 16 record registrations.

The editor snapshots selected records and individual fields. Reopening a preview uses the accepted values and local wording, subject to current field visibility. When a field becomes hidden or private, both previews omit its accepted and tailored values. The prototype's wording control is read only for bound facts such as a degree or project name. Its comparison uses the exact bound record ID and field key. The editor displays missing required titles alongside its preview.

The shared renderer accepts resolved records at version 1 with `standard` or `compact` layout. Both variants use the same fields and reading order. Empty contact or credential records leave no section heading or spacing. Independently selected achievements, contributions and courses render in their own groups. E04 defines nested design slots, and W07 covers changing variants in the design studio.

Run the backend and frontend verification stages above. The recipe and record tests cover exact versions, both variants, missing fields, long text, partial dates, unsafe links and visibility changes. Run `bash deploy/publish.sh` and `bash deploy/test-package.sh` to rehearse migration and rollback with disposable PostgreSQL.

### Tree and theme resolver (E04)

`DesignResolver.Resolve` takes a typed `DesignTree` and a snapshot of the draft item keys and exact component, theme and font versions the caller can use. It reconstructs ordered slots and placement and link indexes. Cycles, shared nodes, incompatible slots, unauthorized selections and excessive expansion return a repair diagnostic. Unplaced roots retain their settings and indexes outside the active order.

Style values resolve from system defaults, the saved theme chain and resume adjustments. A nested provider wraps one child. A preset overlay uses the preset's own declarations, and a subtree replacement uses its full base chain. Component defaults fill missing authored styles. Node overrides affect only that node and its inheriting descendants. Page geometry stays at the root. Each effective token carries its declaration and reference origins. The reset preview resolves the value obtained by removing just that node's declaration.

Run `scripts/verify.sh backend-quality` and `scripts/verify.sh backend-tests`. The synthetic design cases cover repeated projects, approved links and unplaced credentials. The theme cases exercise the navy, purple and green example, reset, font and unit checks, and rejected cycles. E05 consumes the checked tree for template compilation, B08 covers saved design versions and W07 covers the authoring controls.

### Component checks (Q05)

Run `scripts/verify.sh components` after the locked frontend install with the same Linux and Poppler prerequisites as the print stage. The command builds a separate synthetic browser entry point in `frontend/dist/component-check`. It checks the shared resume renderer and the trusted blocks used by the [components-v1 recipe](../fixtures/components-v1.json). Run `scripts/verify.sh backend-tests` for the same fixture's typed tree, recipe and theme checks.

Chromium checks headings and link names in reading order, visible keyboard focus, heading contrast, independent colors and reflow at 360px and 960px. Poppler compares selectable A4 text in order. Empty and restricted cases must produce the same pixels as the ordinary case with the same approved values. Negative controls deliberately change pixels, weaken contrast, hide a link from accessibility and inject a private marker into a print. The backend checks cyclic and recursive inputs and refuses unavailable field bindings.

The print job retains the approved synthetic `ordinary.png` reference for seven days. Pixel comparisons use captures from the same run. The component fixture projects approved fields and draws the custom recipe's leaves. E06 covers document resolution and E12 covers the wider layout and PDF output matrix.

## Render an approved PDF (E09)

The standalone render worker receives the exact format-1 recipient bundle from a reviewed,
frozen revision on stdin. It uses the same Angular print layout and pagination as the editor.
Build the private entry with `ng build editor --configuration production,pdf` after building
`resume-components`. Its output lives in `frontend/dist/print-worker/browser`, outside the
editor and recipient site bundles.

Run the worker on Linux x64 with the pinned Node and .NET versions, the locked frontend install,
and Poppler's `pdfinfo` and `pdftotext` in `/usr/bin`. The broker supplies a unique UUID,
a staging directory owned by the worker with mode 0700, absolute paths to the trusted Node binary,
worker script and asset bundle, and the frozen recipient JSON on stdin.

```sh
dotnet backend/src/TailorFolio.RenderWorker/bin/Debug/net11.0/TailorFolio.RenderWorker.dll \
  JOB_UUID PRIVATE_STAGE /absolute/path/to/node \
  frontend/render-pdf.mjs frontend/dist/print-worker/browser < approved-bundle.json
```

The process starts Chromium with a fresh private home, offline access and a fixed locale and time
zone. The synthetic print origin serves only the approved document and the built scripts, styles
and fonts. The browser starts with a clean environment and its own temporary directory.
The worker verifies actual PDF page sizes, the planned page count, text order, fonts and native
link targets before it stages an output.

The broker can reopen `PRIVATE_STAGE/<job UUID without hyphens>/resume.pdf` after a successful
return. A retry with the same package bytes reopens and verifies the original file. A different
package for the same job or a failed render returns an error. Staging is private and precedes the
separate authorization and activation work in B10 and B11. Use `scripts/verify.sh pdf-worker`
to exercise the worker with synthetic A4 and Letter input, links, extraction and replay.


### Activate a PDF for a share (B11)

Create a distribution with `allowPdfDownload: true` if recipients should see a deliberate download option. The default enables inline viewing once a PDF has been activated. Send an owner-authenticated `POST /v1/workspaces/{workspace}/distributions/{id}/pdf` with the anti-forgery header to render and activate the frozen revision. Retry the same endpoint after a PDF failure. It reuses the private staging job and returns the existing PDF paths after activation. Owner downloads use `GET` on the same owner endpoint.

The hosted viewer uses the returned `viewerPath` for full or ranged PDF requests. Use `downloadPath` for a separate attachment request when it is present. Each request checks the share reference, expiry and withdrawal. Recipients receive no storage path, and cached byte ranges must never be served without the authorization check.

Configure the broker with absolute paths using `SharePdf__Host`, `SharePdf__Worker`, `SharePdf__Stage`, `SharePdf__Node`, `SharePdf__Script` and `SharePdf__Assets`. The [demo release](../deploy/README.md#public-demo-release) supplies these settings. The service can read overrides from `/etc/tailorfolio-render.conf`. Point the worker inputs at the trusted E09 build and private print bundle. Use an existing service-owned staging directory with mode 0700 outside the site root, such as a directory under the systemd state directory. Preserve the staged files while shares depend on them. The broker passes the approved bundle on stdin and starts the worker with a cleared environment. The worker starts Chromium offline using its own temporary directory. Check production paths and permissions before enabling the broker.

The migration adds optional job and activation state. Existing web shares remain readable and start without a PDF. Application rollback may retain activated job pointers and files. Downgrading the migration removes the pointers, requiring operator reconciliation of the private files.

### Review and share a saved revision (W10)

Open **Review and sharing** inside a resume with its layout saved. Check that the current recipient preview loads without a second click, even with a different revision published. History loads separately. With unsaved edits or no saved layout, the dialog shows a private draft preview instead. Saving the default layout requires choosing **Review saved draft**. Choose A4 or US Letter and inspect the paginated recipient preview. Manual-only fields start excluded and can be explicitly included before measuring and approving the preview. Changes to the saved draft or reviewed selection require a fresh approval. The chosen paper size is frozen with the revision and used when restoring it to a private draft.

Before approval, optionally enter a private **Revision name** of up to 100 characters. In **Revision history**, select a revision and choose **Rename revision** to change its name. Save a blank name to remove it. Only workspace members see these names. Renaming leaves the revision number, recipient content, links and homepage publication unchanged.

The RevisionNames migration adds a nullable column. Apply the matching API grants so only that column can be updated on ResumeRevisions. Rolling back the migration drops names and preserves frozen content.

Open a numbered revision to see its exact recipient content. Choose **Manage sharing** to see links and files for that revision. In **Saved resumes**, each revision offers **Open revision** and, when permitted, **Manage sharing**. The **Shared only** filter lists revisions with a current or past web link. It stays selected when returning from a revision. Use **Back to review** for the print preview. **Create web link** issues an expiring link for that revision. Choose **Copy link** or **Open** on a row. Under **More**, use device sharing where available, or choose **Withdraw link** and **Confirm withdrawal**. An issued link identifies the original revision after the current draft changes. **Prepare clean PDF** uses an owner-only distribution and its authenticated download endpoint. The PDF worker and private staging configuration are the same as for B11.

The deployment migration adds an owner-only flag and excludes those exports from recipient row access. Revoking them before removing the flag preserves privacy on schema downgrade. Integration tests exercise the selected paper, private export and revision history, and the Chromium fork check exercises the approval and delivery UI at a phone viewport.

### Hosted viewer (W11)

Open the issued `/r/{reference}` link to read the approved resume in a browser. In **Manage sharing**, choose **More** on the same share and use **Prepare hosted PDF**, then open or copy its `/viewer/{reference}` link. Choose **Allow recipient PDF downloads on this link** when issuing the share if the PDF page should offer a **Download PDF** action.

The web page requests the approved bundle at `/v1/public/shares/{reference}`. The PDF page checks `/v1/public/shares/{reference}/pdf` before loading the first page, changing pages and returning to the tab. The web page also checks access when returning to the tab. The PDF viewer uses a local PDF.js worker, displays page text for screen readers, and retrieves PDF bytes through the inline endpoint. The attachment endpoint is used only when a recipient chooses to download. Withdrawal and expiry deny subsequent requests. A recipient may keep a previously saved copy.

The deploy configuration keeps share references out of access logs and applies no-store, no-referrer and noindex headers to the share pages and data. The Chromium check opens a generated two-page PDF, uses keyboard navigation, exercises explicit download, and checks withdrawal. Run it with `scripts/verify.sh frontend-tests`.

### Distribution link plans (B12)

Create a distribution with the optional `links` array of `{ slot, mode }` entries. Use the handle from the frozen revision's recipient destination inventory as the slot. The default mode is `Direct`. Use `Disabled` to keep the approved label without a hyperlink, or `Unmeasured` to put the same opaque redirect into the shared web document and any new PDF prepared for that distribution. Email and telephone stay direct. Private exports accept direct links only.

Production setup installs the public HTTPS origin through `DistributionLinks__Origin` in the service unit. Set the same option explicitly for development if you need to issue unmeasured redirects. Loopback origins are supported for development. Use a stable origin because a generated PDF contains absolute links. The server takes destinations from the approved bundle. It ignores destination parameters on `GET /l/{reference}` and returns a temporary redirect to the stored approved URL.

Use the owner-authenticated `GET /v1/workspaces/{workspace}/distributions/{id}/links` to read the occurrence IDs, approved destinations and applied modes. A retry with the same request and choices keeps the same map. A new distribution assigns fresh occurrences, including when it uses the same revision. Use `DELETE .../links/{occurrence}` to disable a single unmeasured redirect. Withdrawal and expiry also end redirect access. Previously downloaded PDFs keep their original bytes. Links in those PDFs work through TailorFolio only while their mappings are active.

The migration creates a capability-scoped link table. Existing distributions have no link rows and keep their original bundles and staged PDFs. If downgrading the schema, the migration withdraws distributions issued with changed links before removing the mapping table. Clean copies keep their direct links. Unmeasured redirects do not collect engagement events.

### Measurement eligibility (I09)

The optional `measurement` value on distribution creation defaults to `None`.
An owner can request `WebActivity`, `ViewerActivity`, `DownloadRequests`,
`LinkRequests` and `PdfLinkRequests` as a comma-separated enum string. Private exports accept only
`None`. An enabled deployment pins its current policy version at issuance.
A request made without approved policy stays ineligible if a deployment later
enables measurement. Delivery proceeds in either case. In **Delivery settings**
and the engagement report, check the eight-character copy ID. A copy created
without a policy cannot collect activity. Once a policy is available, issue a
new web link with the required signals and use the new URL. The original
link remains accessible until expiry or withdrawal.

Use the owner-authenticated `GET /v1/workspaces/{workspace}/distributions/{id}/measurement`
to read requested signals, policy and collection versions, and current status.
`DELETE` on the same route turns measurement off, advances the collection version
once and returns the updated state. It leaves the share, approved content, PDF
and existing link mappings available subject to their own access rules.

A deployment with approved policy supplies a positive `Measurement__PolicyVersion`,
`Measurement__DetailDays` and `Measurement__AggregateDays`, and sets
`Measurement__RetentionAvailable=true` only when the corresponding retention
and deletion controls are operational. The detailed period must be at most the
aggregate period, and both are bounded to 365 days. Missing or invalid policy
suppresses eligibility. Update the version when approved policy changes.
The internal gate verifies active delivery, eligible signals, the current
versions, notice, the choice required by the active policy and preview exclusion.
Retention deadlines are bounded by both the policy and the distribution expiry.

This change adds the eligibility check. The I10 intake and persistence task
will use it for observations and retention enforcement. Existing B12 redirects
are unmeasured. The migration defaults existing shares to off. Downgrading
removes measurement settings while preserving delivery records.

### Measurement controls (W12)

Save or open a revision, choose **Manage sharing** and expand **Measurement and
destinations**. New links start with measurement requests off. The owner can
request web or hosted PDF activity, direct web link activations and, when PDF
downloads are allowed, download requests. Each new link has its own expiry and selection. A retry
resumes the original request. **Copy link** reuses the existing share.
**Prepare clean PDF** uses direct links and skips measurement requests.

Inspect the approved destinations before issuing a link. Web destinations can
be direct, unmeasured redirects or disabled. Email and telephone stay direct.
Unmeasured redirects require the configured public link origin. Open **Delivery settings** on a share to inspect its issued destinations and measurement state.
**Turn off measurement** preserves recipient access. **Disable link** stops
one existing redirect on that copy.

The editor reads the server mode from authenticated `GET /v1/measurement-policy`.
If the policy is unavailable the choices stay visible and disabled. Delivery
settings show the original selection even after collection stops. For PDF
activity, select **Hosted PDF activity**, issue the web link and use **More**
then **Prepare hosted PDF**. Send the viewer link. To count download requests,
enable downloads and select **PDF download requests** before issuance.
An offline file cannot report opens or page views.

### PDF link requests

Enable **Links in hosted and downloaded PDFs** on a new web link. In **More**,
prepare the hosted PDF. **Download PDF** saves the same bytes for sending as
an attachment. The owner download works independently of the recipient
download permission. The clean PDF export remains direct and unmeasured.

This signal needs automatic measurement and a stable `DistributionLinks__Origin`.
Use a public HTTPS origin for copies that leave the local machine. Keep the
ASP.NET Data Protection keys available for the lifetime of those links.
Only direct website slots are rewritten for PDF rendering. The web resume,
direct contacts, disabled slots and unmeasured redirects retain their original
delivery choices. Each PDF URL binds a protected share reference, PDF job
and slot. The API checks the active copy and host against the approved
inventory. A measurement opt-out or policy change leaves delivery working.
Withdrawal or expiry ends access, including for links in saved PDFs.

PDF link requests combine viewer and attachment clicks. An online redirect
can also come from a scanner. It does not establish that a person opened
or read a saved file. Known prefetch and privacy headers suppress intake.
The automatic opt-out also sets a preference cookie scoped to `/l/pdf/`
for browser requests to this origin. Another browser or device may not
share this preference.

Apply the PdfLinkRequests migration and refresh both API and worker grants.
The report counts web and PDF requests after filtering and deduplication.
Before a database downgrade restore a pre-upgrade backup if PDF tracking
has been issued. The older constraint cannot represent signal 16 and the
older application cannot resolve protected PDF links.

### Automatic measurement for a configured policy

The default policy requires explicit recipient opt-in. For a demo with a
policy that permits automatic measurement, set
`Measurement__AutomaticPolicyVersion` to the active positive
`Measurement__PolicyVersion` on the API and worker. Leave it unset to use the
opt-in flow. Changing the policy version requires a new matching value.
Use a fresh version for a new production policy so existing shares retain
their original collection limits. The automatic setting applies to all
eligible links issued under the matching version, including existing ones.
It cannot enable a link with no policy, a disabled link or a clean export.

In automatic mode the web and hosted PDF notice responses include a
short-lived `automatic` grant limited to the selected signals. No acceptance
is posted. Automatic and consent-based grants use separate protection
purposes. The viewer shows an inline status and control to stop future
activity. The browser stores only the opt-out preference across automatic
links on the same origin. Blocked storage limits the opt-out to the page.
Global Privacy Control and Do Not Track suppress the offer. Automatic mode
skips the pixel and does not resume sessions across web navigations.
Intake, expiry, revocation and retention checks still apply.

The explicit choice and consent exchanges below describe the default mode.

### Recipient web measurement choice (I10.a)

`GET /v1/public/shares/{reference}/measurement` returns notice text and a
challenge for an eligible web share. The challenge is valid for up to five
minutes. Post the challenge with `accepted: true` to receive an opaque consent
proof for one navigation. A JSON request without an affirmative choice returns
204 with an empty body.
An unavailable or mismatched share, invalid challenge or expired challenge
returns 404 when requesting a proof. An ineligible share also returns 404 for the notice.

The proof expires within 30 minutes of the notice request and by share expiry.
Retries of a challenge reuse its navigation and proof expiry. Verification
checks the live share, frozen revision, approved policy and collection version.
The API uses ASP.NET Core Data Protection and issues no measurement cookie.

### Web page request intake (I10.b)

After opting in, a recipient client can send the proof in a JSON body to
`POST /v1/public/shares/{reference}/measurement/page-request`. A request
accepted for an eligible web navigation returns 204. Its retries also return
204 and keep the original observation time. An invalid proof or unavailable
measurement returns 404. The share bundle, notice and choice routes leave
event creation to this endpoint.

Intake checks the proof and revalidates the share and collection version before
writing. PostgreSQL checks the live share again under the API role's insert
policy. Each raw request is stored with server-issued identifiers, server time
and policy deadlines. The worker deletes raw rows after their detail deadline,
which can be earlier than the share expiry. This signal measures a request.
The recipient UI (I10.c) offers the choice once on an eligible web share. The
reader can continue without measurement or explicitly allow a raw page request.
Returning to the same tab keeps the current choice while the page rechecks
access. The choice and proof stay in memory for the current navigation.

### Foreground web visibility (I10.d)

Once the raw page request succeeds, the browser waits until the resume is
available in the foreground for one continuous second. Hiding the tab or
rechecking resume access resets the interval. The browser sends the same consent
proof to `POST /v1/public/shares/{reference}/measurement/page-visible` once
per navigation. It stops waiting at proof expiry or when the share view closes.

The API rechecks the live share, requires a matching page request at least one
second old, and stamps the first accepted signal with server time. Replays keep
that timestamp. The signal records observed foreground state. Classification
is later work.

### Web session correlation (I10.e)

After a raw page request is recorded, its 204 response includes an opaque
`X-TailorFolio-Session` handle and `X-TailorFolio-Session-Expires` timestamp.
The handle expires 30 minutes after the recorded request or at share expiry,
whichever comes first. A retry uses the original request time. A later eligible
navigation renews the window while keeping the same server-issued session ID.

The recipient client keeps one scoped handle in tab session storage. On a
reload, the browser sends it only after a fresh opt-in to the same share.
Declining clears the matching handle. A navigation with an expired, mismatched
or unavailable handle starts a separate session when its consented request is
recorded. The stored ID groups eligible navigations for reporting within that
share.

### Optional web pixel (I10.f)

Set `Measurement__WebPixelEnabled=true` on deployments with an approved
measurement policy to enable the pixel. The default is off. The recipient
notice describes the image request when enabled, and an admitted page request
returns a separate, short-lived `X-TailorFolio-Pixel` ticket when the recipient
opted in to that notice.

The browser requests the first-party GIF at
`GET /v1/public/shares/{reference}/measurement/pixel` with the ticket in the
same header. The ticket expires at the earlier of five minutes after the
original page request or the consent deadline. The API checks the live share
and matching navigation, and records at most one pixel timestamp on that page
request. The existing detail retention deadline covers both observations.

The endpoint returns the same transparent, uncached GIF for all ticket
outcomes. Only a regular GET with a valid ticket can record a pixel. The
recipient's foreground signal runs independently of the image request. A
recorded pixel represents an image fetch.

### Hosted PDF viewer consent (I10.g)

A ready hosted PDF with viewer activity enabled can offer independent consent
at `GET /v1/public/shares/{reference}/pdf/measurement`. The viewer requests the
notice after rendering a page. Post the challenge with `accepted: true` to
receive a proof bound to the share, staged PDF, policy and collection version.
The challenge lasts up to five minutes. The proof lasts up to 30 minutes from
the notice request, bounded by share expiry.

After opt-in the viewer posts the proof to
`/v1/public/shares/{reference}/pdf/measurement/viewer-request` and receives
204 for a recorded start or eligible replay. The same challenge keeps one
session across retries. Page changes keep the viewer's choice in memory.
PDF byte ranges use their delivery route. The worker removes raw viewer
requests after their detail deadline.

### Hosted PDF page visibility (I10.h)

When the staging manifest includes a verified page count, the viewer notice
offers page visibility measurement. After a consented viewer start, a
foreground page qualifies when its canvas
occupies at least half of the smaller of its area and the viewport area for a
continuous second. Hiding the tab, changing pages, or falling below that
threshold resets the interval. The viewer posts the session proof and page
number to `/v1/public/shares/{reference}/pdf/measurement/page-visible`.

The API checks the current PDF share, recorded viewer start, and page number
against the page count verified by the isolated renderer. It records each
distinct page once per viewer session. Page observations expire with that
session's retained details. Page measurement requires a staging manifest
with a verified page count.

### Explicit PDF downloads (I10.i)

When the hosted PDF allows downloads and its owner requests download
measurement, the recipient notice offers that choice. An opted-in download
button submits the consent proof and a new intent ID in the attachment POST
body. The server opens the authorized PDF before attempting measurement,
rechecks consent and policy against the active share, and records one request
per intent. The event represents an accepted attachment request. Measurement
has a bounded time budget, and the worker deletes expired download records.

Recipients can download by GET. The attachment POST also serves the authorized
PDF when its optional proof is expired, invalid, or unavailable.

### Direct web link measurement (I10.j)

Selecting **Direct links opened on the web resume** offers recipients an
optional choice. After opt-in, a browser activation of a direct HTTP or HTTPS
resume link sends the proof, approved slot handle and a fresh intent ID to
`POST /v1/public/shares/{reference}/measurement/link-request`. The link
navigates normally even if reporting fails. The database resolves the
occurrence against the current share and rechecks policy and collection
versions at insert time. Retries of the same intent and occurrence produce
one raw request. Expired details are deleted by the worker.

Email links, telephone links, unmeasured redirects and PDF link activations
remain outside this intake. Link-only consent does not authorize page,
foreground or pixel observations. Link observations store opaque handles and
server time. They do not store an address or establish that a person reached
the destination.

### Queue processing and stale measurement (I10.k)

Link intake stores an idempotent pending event with the admission time, frozen
revision, approved occurrence, policy and collection versions, and retention
deadlines. A pending row is outside the processed observation set. The worker
processes bounded batches under its restricted database role. It promotes an
event only when the current worker policy, share, approved occurrence and
retention still match. It discards stale and expired events. Promotion and
discard update the queue transactionally, and a retry after promotion keeps
the same processed observation. Observations already recorded before the
migration retain their processed status.

The API and worker should use the same deployment measurement settings.
In the systemd deployment both can load `/etc/tailorfolio-measurement.conf`.
Restart the API after changing policy settings and let the next worker run
resolve the queued events against that policy.

### Engagement classification history (I11.c)

After processing queued link activations and expiring raw details, the
restricted worker scans retained web navigations and processed link events in
bounded batches. It appends one decision per observation and classifier rule
version. The current rules leave unvalidated surfaces unknown. Older decisions
remain available alongside newer rule versions until the underlying raw detail
expires, at which point PostgreSQL removes the associated decisions. A pending
link activation becomes eligible for classification after promotion.

### Owner engagement reports (I11.d)

Authorized owners can read `GET /v1/workspaces/{workspace}/revisions/{revision}/engagement`
with required `from` and `until` local dates. The start date is inclusive and
the end date is exclusive. Supply an IANA time zone with `timeZone` or use the
UTC default. The response includes the corresponding UTC boundaries. Optional
`distribution`, `occurrence` and `linkClassification` filters narrow the
report. An occurrence requires its distribution. The occurrence and
classification filters apply to link metrics.

The report computes first and repeat labels across retained history before
applying the display window. Newly measured copies record when collection
began. Earlier copies and copies with expired detail or pending classification
can show partial history and a first-observed label. Unapproved traffic
supports request counts and an insufficient-evidence indicator. Offline opens
are unavailable. The response shows when the report was computed and the
latest contributing classification decision. The pending classification count
includes retained observations through the end of the report window.

The report reads a consistent, owner-authorized snapshot and omits raw event
identifiers and share URLs. It accepts windows of up to 366 local days.
Scope requests to one distribution or an earlier end date if a report exceeds
its distribution or retained observation limits.

### Web and PDF link parity (E11)

The web share and private print worker use the same approved link inventory for a distribution. A clean copy uses the approved destination. A redirect copy uses the opaque URL assigned to its logical slot. A disabled slot keeps its label and produces no hyperlink. Email and telephone actions use their direct destinations in either copy.

The print worker checks each laid-out link against its approved slot. Inline anchors yield separate clickable rectangles when a link wraps. The worker reads actual PDF annotations with the locked PDF.js package and compares each rectangle's page, position and URL to Chromium's print layout. It fails staging if a rectangle is missing, points elsewhere, or appears outside the approved plan. A replay of an already staged job preserves its original bytes.

Run `scripts/verify.sh pdf-worker` to compare the recipient page and staged PDFs for a clean copy and two independently issued redirect copies. The synthetic fixture covers a wrapping link, two placements with the same approved URL, a disabled label, and direct email and phone actions.

### Hosted delivery validation (Q08)

`scripts/verify.sh pdf-worker` also runs the hosted delivery check. It uses the
packaged ASP.NET host, disposable PostgreSQL, the extracted renderer archive,
and the built Angular app. A fresh demo workspace exercises profile validation, a custom component, draft isolation, printing and web link withdrawal at phone and desktop sizes. To rerun just the hosted check after
building the worker, frontend and print assets, run
`scripts/verify.sh hosted-delivery` from the repository root.

The check freezes a multipage synthetic revision with a hidden field and
two placements of the same approved destination. It issues a clean copy
and a separate copy with unmeasured redirects. It compares PDF annotation
rectangles, checks protected byte ranges, and verifies that the viewer and
explicit download receive the exact staged bytes. It disables measurement
before disabling a single redirect, then withdraws the share while the
viewer is open. The clean copy remains accessible. The test fixture uses
a loopback API and removes its database, staged files and browser state
on exit.

The delivery check also enables a test-only measurement policy for the
disposable API and worker. A separate owner session issues a measured share.
A recipient declines measurement, then opts in on a new visit, clicks one
of two identical links and allows PDF measurement. The browser revisits a
page and retries a click to check deduplication. The external destination
is intercepted locally. All measurement requests reach the packaged API.

After the restricted worker runs, a new browser session checks the report
at 1440, 390 and 320 pixels. It verifies one visible navigation, one unknown
link request, two distinct PDF pages and one download. It exercises filters
and confirms the share remains readable after disabling measurement.
Another copy expires through the normal API. No production settings change.

### Measurement verification (Q09)

Run the focused backend checks from `backend/`. The integration host provisions
disposable PostgreSQL through Aspire.

```sh
dotnet test tests/TailorFolio.Api.IntegrationTests --filter 'FullyQualifiedName~Revisions'
```

The revision suite verifies disabled collection with continued delivery,
independent copies and link occurrences, opaque recipient handles, and
deduplicated explicit PDF downloads. The download check temporarily revokes
only the test API role's measurement insert privilege. It verifies that the
recipient still receives the exact staged attachment, that no observation is
written, and that the same intent can be recorded after access is restored.
The Q08 hosted delivery check above captures the browser and PDF behavior.

The following synthetic scripts seed I12's classifier evaluation. Record the
label from the scripted actor and action before looking at the resulting
signals or classifier decision. Give each row a fresh copy and record its
distribution, occurrence when applicable, wall time, and observable evidence.
Keep the evaluation rows out of tuning. The ambiguous cases deliberately
lack independent attribution. These scripts do not establish production
accuracy or approve a surface for classification.

| Case | Split | Surface | Independent label | Script |
| --- | --- | --- | --- | --- |
| W-T1 | Tuning | Hosted web navigation | Human | A reader opens the page and makes it visible in a foreground tab. |
| W-T2 | Tuning | Hosted web navigation | Scanner | A test scanner checks one hosted URL using a GET without a browser. |
| W-T3 | Tuning | Hosted web navigation | Preview | A test chat preview fetches the page metadata without opening a tab. |
| W-T4 | Tuning | Hosted web navigation | Ambiguous | Replay an unattributed request with no foreground evidence. |
| W-E1 | Evaluation | Hosted web navigation | Human | A reader opens the page in a background tab and later activates it. |
| W-E2 | Evaluation | Hosted web navigation | Scanner | A test scanner follows several supplied hosted URLs in rapid succession. |
| W-E3 | Evaluation | Hosted web navigation | Preview | A test preview fetches the same URL twice after a message edit. |
| W-E4 | Evaluation | Hosted web navigation | Ambiguous | Replay an unattributed navigation that ends before visibility can be confirmed. |
| L-T1 | Tuning | Hosted web link | Human | A reader activates an approved direct link from a visible resume. |
| L-T2 | Tuning | Hosted web link | Scanner | A test scanner extracts and requests each destination from the resume. |
| L-T3 | Tuning | Hosted web link | Preview | A test preview fetches an extracted destination to create a card. |
| L-T4 | Tuning | Hosted web link | Ambiguous | Replay an unattributed destination request without an activation. |
| L-E1 | Evaluation | Hosted web link | Human | A reader activates two placements of the same destination. |
| L-E2 | Evaluation | Hosted web link | Scanner | A test scanner revisits selected extracted destinations after an initial pass. |
| L-E3 | Evaluation | Hosted web link | Preview | A test preview refreshes a card for an extracted destination. |
| L-E4 | Evaluation | Hosted web link | Ambiguous | Replay a destination request whose associated page has no reliable activation record. |

Record whether each script produced a retained measurement row. For example,
a destination fetch alone can bypass TailorFolio's link intake. Keep those
cases in the coverage record and leave their classifier outcome unavailable.

### Classifier evaluation (I12)

The PostgreSQL replay uses one synthetic copy per actor and exercises the
recipient endpoints, queue, classification batch and owner report. Actor
labels come from the scripted actions. A foreground page and explicit link
activation represent the human case. The ambiguous case submits consented
signals without independently corroborated visibility or a gesture. Scanner
and preview cases fetch the hosted bundle without consent. This replay is a
coverage and behavior check for `rules-1`.

| Surface | Actor scenarios | Retained decisions | Unknown | Human actions missed | Likely-human precision | False firsts emitted |
| --- | --- | --- | --- | --- | --- | --- |
| Hosted web navigation | 4 | 2 | 2/2 | 1/1 | Unavailable (0 predictions) | 0 of 0 emitted first views |
| Hosted web link | 4 | 2 | 2/2 | 1/1 | Unavailable (0 predictions) | 0 of 0 emitted first clicks |

The human and ambiguous scenarios produce one retained decision each per
surface. The scanner and preview fetches produce no decisions. Those cases
provide no denominator for scanner or preview detection among retained
events. Reported web activity contains one visible navigation across the
four cases and zero first or repeat views. The link series contains two
requests, both unknown, with zero first or repeat clicks.

Separately, the six-request counting fixture changes an earlier first click
to suspected automation. The full series keeps six requests and one first,
repeat drops from two to one, and automation rises from two to three. In
the filtered window, the next qualifying click becomes first, changing
first from zero to one and repeat from two to one. This is a controlled
classification revision supplied by the fixture.

**D05 decision.** Keep hosted web navigation and hosted web link classification
unvalidated. The replay measures no likely-human predictions and has no
retained scanner or preview examples. Approval needs independently labeled
retained samples and reviewed thresholds for each surface. Keep hosted PDF
starts, distinct pages and intentional downloads as observed counts. Offline
PDF opens and classifier outcomes for PDF actions or unmeasured redirects
remain unavailable.

Run the live replay and counting checks from `backend/`.

```sh
dotnet test tests/TailorFolio.Api.IntegrationTests --filter 'FullyQualifiedName~ClassifierEvaluation|FullyQualifiedName~OwnerEngagementReport'
```

### Owner engagement dashboard (W13)

Open a saved revision in **Review and sharing**, choose **Manage sharing** and then **View engagement report**.
The report opens on a separate page and loads the last seven days in UTC. **Back to sharing** returns to that revision's links and files.
The 7, 30 and 90 day shortcuts include today in the selected time zone.
**Refresh** updates the report without losing the selected filters or breakdown.

Open **Filters** to set a custom range and IANA time zone. Both dates are included.
The client sends the following calendar day as the API's exclusive end date.
Select a delivery copy to filter by one of its link placements. The copy ID prefix
matches the delivery card. Placement and classification filters apply only to link
requests. Web and hosted PDF counts use the same copy and date window.
**Clear filters** keeps the current date range and zone. **Reset filters** restores
the initial seven days in UTC. Escape cancels edits.

Choose **Show breakdown** for page requests, PDF downloads and detailed counts.
Each bar shows a placement's share of direct link requests in the filtered report.
Expand a placement to inspect its destination host and counts.

Read coverage per copy. Partial history can produce first-observed labels.
Measurement disabled can coexist with retained history. Unknown requests
and suspected automation are shown separately from first and repeat
activity. Offline PDF opens are unavailable.

### Output assurance (E12)

Run `scripts/verify.sh pdf-worker` to compare the editor's reviewed paper preview, a hosted recipient page and the isolated worker's staged PDF. The synthetic output corpus starts from an approved semantic document. It covers the Standard, Compact and Timeline Experience variants, a Skills tag and the rendered leaves of the custom Project recipe. The existing engine tests cover recipe and placement resolution.

The matrix runs Latin, Devanagari, Telugu and mixed-script text on A4 for each current starter layout. Four extra A4 cases cover a serif fallback, a wrapping URL, an oversized paragraph, and a missing optional section. It checks accessible heading and link order, text extraction and page boundaries, link annotations, visible styles, narrow-screen width, and embedded font subsets with Unicode maps. The component and PDF worker smoke tests also cover US Letter.

The frontend build carries the locked Noto Devanagari and Telugu font files and OFL notices. The preview gives the bundled faces priority for their script ranges and lets the existing platform fonts handle Latin text. Chromium checks the actual faces used by the browser because PDF Type 3 subset names can be shared by different source faces. The column layout top-aligns its tracks so short sections do not stretch their tags to match a taller column.

The suite records case results and captures the first editor and PDF page and the recipient view for one mixed-script case in each layout. Find the local assets under `frontend/artifacts/output-assurance/` or the CI artifact named **output-assurance**. The recipient view uses a 360px viewport for reflow checks and 960px for the reference images.

### Visual resume blocks (E13)

The gallery lists the newest version of each starter. Keep previous versions in the seed so existing designs resolve their original recipes and cover labels. The six specialized layouts below place Contact after About and retain the Stitch column proportions. Each appends selected achievements and active manual text to the main region.

| Starter | Main reading order after Contact | Supporting region |
| --- | --- | --- |
| Professional | Experience, projects, education, certifications, compact skills | None |
| Graduate | Education, experience, projects, compact skills, certifications, awards | None |
| Technical portfolio | Projects with inline links, compact experience | Skills tags, education, certifications (2 to 1) |
| Impact first | Timeline experience, awards | Education, certifications, compact skills (2 to 1) |
| Regulated profession | Certifications, experience | Education, publications, compact skills (3 to 2) |
| Research | Education, publications, projects, experience, awards | None |

Review unmatched records under Needs placement before saving. Layout changes use the private draft and gallery thumbnails use an isolated fictional profile. The application bundles Inter for controls. Resumes retain their own authorized font choices and block overrides.

The host reads the embedded [record definitions](../backend/src/TailorFolio.Domain/Catalog/record-components.json) and [starter layouts](../backend/src/TailorFolio.ResumeEngine/Designs/starter-layouts.json) at startup. The studio library exposes variant IDs and labels for the selected component version. Version layout or component changes in the seed data and keep referenced definitions available. Existing catalog IDs still use the EF catalog migrations.

In **Design**, select a mapped line on the canvas or a block in the layout tree. Expand **Component and theme** for variants. Adjust typography, color or spacing in the properties panel. Empty values inherit from the design. Drag blocks within a compatible sibling group or use the move buttons. Use **Undo** and **Redo** before saving the design. Collapse **Resume layouts** to keep the section controls in view, or use **Hide layout panel** on desktop for more canvas space.

Select a field under **Content** in properties to edit its wording. Save or undo design edits first because both operations advance the same draft version. **Save wording** updates only this resume and refreshes the design. Source facts remain managed in Master profile.

Select a starter in **Layouts** (**Layout** on phones) to update the canvas in place. Under **Sections**, choose a destination or use the arrows to reorder a section. **Not included** sets the item aside. Use **Undo** to restore the previous layout or save the design to keep it. Open **Review and sharing** to review the saved draft, name a revision and approve it with a reviewer or admin account. From **Manage sharing** on a saved revision, **View engagement report** opens a separate page. Test refresh and browser Back with the same revision selected.

All nine current starters include active manual text and achievements. Version 2 of the three general layouts includes all standard record types. Version 3 of each specialized layout keeps its curated sections and flags unmatched records for placement. An empty sidebar stays available as a destination in Studio and takes no space on the printed page.

Open a draft in Design Studio, select an Experience record and choose Standard, Compact or Timeline. Standard stacks the title and employer and aligns the dates. Compact places the title and employer on one line when space permits. Timeline adds a decorative marker to the record heading. Select a skill to try Tags. Use paper preview and the PDF worker to compare the same visible text, links and layout.

New projections carry optional presentation metadata. Owner field mappings stay separate from recipient content. Existing approved rendering packages without the metadata remain readable.

Run `scripts/verify.sh frontend-tests` for the unified application build and UI tests. Run `scripts/verify.sh backend-tests` for design, eligibility and version tests. Run `scripts/verify.sh pdf-worker` to confirm layout geometry, extraction, links and immutable replay on A4 and Letter.
