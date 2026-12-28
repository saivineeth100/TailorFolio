# Deploy TailorFolio on Linux

The [Verify TailorFolio workflow](../.github/workflows/verify.yml) builds and tests the application on GitHub. After **CI Passed**, a push to `main` or a manual run on `main` can deploy those same packages through SSH on port **222**. Pull requests never run the deployment job.

## First installation

1. Point `tailorfolio.saivineeth.com` to the server. Check any AAAA record too. Ports 80 and 443 must reach Nginx, including the HTTP challenge path. The GitHub runner must be able to reach SSH on port 222.
2. Use a Debian or Ubuntu server with systemd, Bash, Python 3, curl, GNU tar and a running Nginx that includes `/etc/nginx/sites-enabled/*`. Setup uses the existing Certbot account for the shared server or a certificate already under `/etc/letsencrypt/live/tailorfolio.saivineeth.com`.
3. In [Actions settings](https://github.com/saivineeth100/TailorFolio/settings/secrets/actions), configure the values below. Prefer a protected `production` environment restricted to `main`. The deployment key has administrative access. Review changes to the workflow and deployment scripts before merging.
4. Once this workflow is on `main`, open [Verify TailorFolio workflow](https://github.com/saivineeth100/TailorFolio/actions/workflows/verify.yml), select **Run workflow**, choose **main** and check **Install ASP.NET Core 11 and PostgreSQL if absent, initialize the catalog and configure systemd, Nginx and TLS**. Run it once. A normal push before initialization will stop at the setup check.
5. Confirm **Deploy TailorFolio** passes. Check both site names externally. The workflow checks HTTPS at the origin, then checks public liveness from the GitHub runner.

| Actions setting | Value |
|---|---|
| Secret `SERVER_IP` | Server IP only |
| Secret `SSH_KEY` | Multiline private deployment key usable in batch mode |
| Secret or variable `SSH_USER` | Linux account that can run `sudo -n bash`, or root |

The workflow pins the public RSA fingerprint as `SSH_HOST_FINGERPRINT`. Before login the runner checks the server key against this pin and uses that exact key for strict SSH verification. The old `SSH_HOST_KEY` setting is unused. For a planned key rotation, run `ssh-keygen -E sha256 -lf /etc/ssh/ssh_host_rsa_key.pub` in a trusted server console and update the fingerprint through a reviewed change to the workflow. Never use an unverified connection as the source of a new pin.

Setup uses `/usr/bin/dotnet` when it provides stable .NET and ASP.NET Core 11. Otherwise it installs the ASP.NET Core 11.0.1 runtime under `/opt/tailorfolio` on x64 or Arm64 and verifies the Microsoft archive against its pinned SHA-512 before extraction. Only TailorFolio uses the resulting `/opt/tailorfolio/dotnet` link. To patch the private runtime, update the version and both hashes in `runtime.sh` from [Microsoft release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json) and rerun setup.

Setup installs missing PostgreSQL and Certbot packages through APT. It uses a local PostgreSQL cluster on port 5432 with peer authentication over `/var/run/postgresql`. A stopped or nonstandard installation needs operator review. Setup refuses to adopt an existing database or role with the target names. It provisions the restricted `tailorfolio_api` login with `createuser`. EF creates the `tailorfolio` database on first startup. Back up this database separately.

## Routing and verification

Only `/etc/nginx/sites-enabled/zz-tailorfolio` is installed for this site. The server blocks use the exact hostname and their own ACME webroot and certificate. Setup runs `nginx -t` before graceful reloads. Normal releases leave Nginx configuration alone. Setup also records the public origin for distribution redirects in the installed service unit. One native service, `tailorfolio.service`, listens on `127.0.0.1:15101`. The server requires neither Docker nor Node.js.

| HTTPS path | Expected result |
|---|---|
| [Public resume](https://tailorfolio.saivineeth.com/) | Read-only recipient app |
| `/r/{reference}` and `/viewer/{reference}` | Hosted web and PDF pages. Document and PDF requests require an active share. |
| `/viewer/{reference}/file` and `/viewer/{reference}/download` | Authorized inline ranges and the separate optional attachment |
| [Editor](https://tailorfolio.saivineeth.com/admin/editor/) | Workspace checks for the `User` role |
| [Administration](https://tailorfolio.saivineeth.com/admin/) | Workspace checks for the `Admin` role |
| [Users](https://tailorfolio.saivineeth.com/admin/users/) | Admin-only account status and role changes |
| `GET /v1/access/editor` and `GET /v1/access/admin` | 401 without an owner session, 403 without the role, 204 with the role |
| `GET /l/{reference}` | Temporary redirect for an active approved link occurrence |
| `GET /health/live` | 204 with no body |
| `GET /v1/designs?kind=component` | 401 without a valid owner cookie |
| `POST /mcp` | 401 without a valid bearer token, 403 without effective catalog permission |

When upgrading to W11, run the workflow on `main` with the setup input checked to install the hosted page routes and serve the PDF worker with its JavaScript MIME type. The site serves three page directories directly and returns 404 for missing files and unknown routes. The private editor uses cookie sign-in. CI tests the authenticated profile on disposable PostgreSQL using the published host and setup grants. The existing site's sessions grant no access here.


After upgrading to B12, run setup to install the redirect route with capability access logging disabled and set `DistributionLinks__Origin=https://tailorfolio.saivineeth.com` in the installed service unit. The deployment restarts the service with that setting. Keep the public origin stable so links in generated PDFs keep the intended hostname.

## Updates and recovery

Leave both manual inputs unchecked for normal releases. Pending migrations apply automatically. Before the first deployment of the reset on an existing database follow [baseline adoption](#baseline-adoption). Review the EF migrations, permission scripts and backups before merging. Split incompatible changes across releases.

Under the deployment lock, [release.sh](release.sh) runs the staged host with `--migrate-only` as local `postgres`. This invokes the same EF initialization as HTTP startup, verifies the heading component and User role, then exits without opening a port. The normal package contains compiled migrations. EF creates the database if missing and applies pending catalog and account migrations in order, including their initial data. Each context commits separately. A failure stops activation. Review the error and retry after fixing it. Earlier committed migrations remain in place.

The systemd web service uses the restricted API login. It reads both histories on startup and needs no DDL privileges on a current database. Never run the HTTP server as the migration administrator. The worker skips startup migration entirely.

[API access](api-access.sql) is the single privilege list for the combined PostgreSQL database. Run by the release as `postgres`, it reconciles direct access to listed tables and columns in one transaction. Under `tailorfolio_api` it checks effective privileges and forced row security without reading owner data. Unexpected access inherited from another role stops activation. Update the list when access changes. The worker has its own restricted views and privileges.

After web activation, each deployment restores the restricted worker grants and scheduling views when the timer is enabled and active and the service runs under the existing worker account. This also repairs a database recreated by EF. Leave both workflow options unchecked for a normal release on a provisioned server. The `--check-worker` command uses EF to verify both scheduling views under the worker identity without reading job data, running migrations or claiming work. A warning on a normal release means queue operation remains unverified.

CD serializes deployments, rejects stale commits, checks database access, switches `/opt/tailorfolio/current` to a fresh directory and restarts only `tailorfolio.service`. Backend requests may briefly fail during restart. On a failed origin check, CD switches back and restarts the previous release. A failed initial release stops the service. No database changes are reversed.

Inspect `sudo journalctl -u tailorfolio.service -n 100` and `sudo nginx -t` on failure. For a manual rollback, pause deployments, inspect `readlink -f /opt/tailorfolio/current` and `ls -lt /opt/tailorfolio/releases`, and select a compatible, previously successful directory. Replace `release-XXXXXXXX` below with its actual name.

```bash
cd /opt/tailorfolio
sudo ln -s /opt/tailorfolio/releases/release-XXXXXXXX .rollback
sudo mv -Tf .rollback current
sudo systemctl restart tailorfolio.service
curl -fsS --resolve tailorfolio.saivineeth.com:443:127.0.0.1 https://tailorfolio.saivineeth.com/health/live
```

### Account setup and rollback

Before activating the account API, configure a root-only `/etc/tailorfolio-mail.conf` with systemd environment entries for `Mail__Host`, `Mail__Port` (default 587), `Mail__From` and optional `Mail__User` and `Mail__Password`. Use an SMTP relay with STARTTLS. Ordinary startup never migrates. Keep migration credentials separate from the runtime role.

The [C# Identity seed](../backend/src/TailorFolio.Persistence/Seeding/DemoUserSeed.cs) installs the [shared User account](../README.md#sign-in-to-the-editor) and one workspace with InitialAccount. The database restricts its role. Never grant this identity administrator access.

Keep recovery disabled for this public login. Revoke its sessions before retiring it. Never reuse the public password for a private account.

Verify the first administrator by email and obtain their UUID from the authenticated session. Run this command on the server, substituting the verified UUID. It uses local peer authentication and exits without starting HTTP. Never set `ConnectionStrings__Operator` on the web or worker service.

```sh
cd /opt/tailorfolio/current/api
sudo -u postgres env 'ConnectionStrings__Operator=Host=/var/run/postgresql;Database=tailorfolio;Username=postgres' \
  /opt/tailorfolio/dotnet TailorFolio.Api.dll --bootstrap-admin ACCOUNT_UUID
```

Check for `Allowed=True`. A refusal returns a nonzero exit code. Both outcomes are audited. An existing administrator, including a locked account, prevents further bootstrap. Use the authenticated management API for subsequent changes.

Roll back application binaries to the previous release while preserving account data. Reverting AccountContext to migration 0 deletes accounts, workspaces, sessions and role history. Use that destructive check only on disposable databases.

### Account operations

InitialAccount includes workspace defaults, receipts, immutable audit and outbox rows and leased work. Keep retry history and pending work together. Forced owner policies apply. The API role has no direct Work table privileges. Never run the API as the migration owner.

Restore the entire database from backup for disaster recovery. Downgrading the baseline to zero deletes all account data.

## Install the private queue worker (Q04)

After InitialAccount, obtain production approval and dispatch Verify TailorFolio on main with only **Install the private queue worker** selected. Alternatively run `bash deploy/worker.sh true` as root from the matching unpacked release after web activation. The script checks readiness first, refuses to reuse an incomplete installation and creates a fresh system identity, restricted peer login and administrator-owned scheduling views. It runs a batch before enabling the timer. The install option is only required once. Subsequent releases reuse the login and leave the service and timer configuration unchanged.

If worker setup fails the web release remains active. Review `systemctl status tailorfolio-worker.timer`, `journalctl -u tailorfolio-worker.service -n 10`, the service account, [database grants](worker.sql) and installed units before completing a partial installation. Run `bash deploy/worker.sh` from the unpacked release to repeat access repair and verification. A missing or disabled login, an elevated login or an unexpected view owner blocks repair. The deployment fails if repair or the subsequent readiness check fails. An absent or disabled timer is left alone on normal releases. Recovery restores access only. Deleted jobs and data require a backup.

The service uses the current API binary in a separate process with no HTTP listener, mail settings or web credentials. Each invocation handles up to 100 due owner/client scopes. The timer waits five seconds after each run. Inspect journal counts for depth, oldest unfinished age, expired leases, cumulative terminal failures and activations. Investigate increasing age, repeated expiries or increases in failures. Check PostgreSQL access and available disk space before restarting. A terminal failure needs operator review. Never reset a lease or expose a staged file to recover work.

Keep /var/lib/tailorfolio-worker on persistent local storage outside all document roots. The directory is private to the worker (0700). Back it up with the database. This single-host adapter stores immutable print-defaults manifests, not PDFs. Only a ready Work.Result selects an output. Hourly cleanup deletes losing attempts for terminal jobs. Missing decisions retain files for investigation.

Before rollback to a release without queue support, stop and disable the timer and stop the service. Preserve the private directory and Work rows. To withdraw access, stop and disable the timer first, then disable login for tailorfolio_worker and revoke its grants. Drop worker_finished and worker_schedule before downgrading the Operations schema.

## B04 profile storage and B05 matching context

InitialAccount includes ProfileRecords, ProfileVersions and ProfileFields with forced workspace isolation and composite foreign keys. JobVersions, EvidenceVersions, VocabularyVersions, TagTerms and TagLinks use owner policies with API read and append access. Workers and public delivery receive no profile access.

Preserve profile revisions and retry keys together during recovery.

## I03 client grants

Review ClientGrants and DraftProposals in InitialAccount. Confirm forced row security and restricted grants before enabling delegated access. Only the API role can read and insert ClientGrants and update Version and Revoked. Workers receive no grant access. Readiness also checks access to component versions, draft designs, placements and the active design pointer.

For [OAuth configuration](../docs/DEVELOPMENT.md#mcp-grant-enforcement-i03), use a systemd drop-in for the API with the trusted HTTPS issuer and resource settings. Leave them unset until the issuer is configured. Verify connected clients and revoke obsolete grants before changing issuer or restoring a database. Keep the database when rolling back binaries. Block external MCP access before reverting to a build without live checks. Downgrading to MatchingContext drops consent and revocation history.

## Publish the homepage resume

The account migration carries forward the previously public resume as the initial site publication. The root page reads the stored recipient bundle at `GET /v1/public/resume`. The release applies InitialAccount and reconciles `deploy/api-access.sql` before starting the API. The runtime database role has read access to the publication and can call the restricted publication function.

Sign in with both Admin and User roles and open your own resume. Under **Review and sharing**, approve the saved draft or select a revision from history. Choose **Set as default resume** and confirm **Publish revision N**. Anyone can see the recipient content, including visible contact details. Draft edits stay private. To roll back, publish a previous revision. If someone else changes the homepage during confirmation, refresh the status and review the current publication before retrying. The shared demo account cannot publish.

For operator publication, review and freeze the site owner's resume using the [revision API](../docs/DEVELOPMENT.md#private-resume-revisions-b09). As the deployment database operator, use the verified owner account ID and the frozen revision ID returned by the API.

```sh
cd /opt/tailorfolio/current/api
sudo -u postgres env 'ConnectionStrings__Operator=Host=/var/run/postgresql;Database=tailorfolio;Username=postgres' \
  /opt/tailorfolio/dotnet TailorFolio.Api.dll --publish-homepage OWNER_UUID REVISION_UUID
```

The EF command replaces the current publication in one transaction. A missing revision, a mismatched owner or a revision from the shared demo account leaves the current publication in place. To withdraw the homepage, replace `--publish-homepage OWNER_UUID REVISION_UUID` with `--withdraw-homepage`. The public API then returns HTTP 404 and the page displays its unpublished state.

## Baseline adoption

Fresh installations use the normal release. Existing databases must never replay the new initial migrations over live tables. Use this one-time procedure for the combined database only. Separate connections require separate verified histories and a DBA-reviewed transition. The packaged helper refuses incomplete, mixed, unknown or already adopted histories.

1. Pause deployments, API writes, workers and operator jobs. Take a full backup, including roles, and **restore it to an isolated PostgreSQL 18 instance**. Keep the previous release. Upgrade older installations through the last pre-reset release first.
2. Compare schema-only dumps of the restored copy and a reference database installed from the previous release at `0a255de`. Include indexes, constraints, policies, forced RLS, triggers, permissions and any worker views. Compare both with a clean new package. Resolve unexplained drift before proceeding. Verify the demo ID, normalized address, User-only role and workspace, catalog, recipient publication or withdrawal, and owner data counts. The script checks history names only. It cannot detect out-of-band edits.
3. Expected differences include column order, equivalent UUID array defaults, equivalent policy expressions and trigger formatting. The new model adds an active-design index. The helper installs it using the packaged EF statement. Existing databases keep the deferred foreign key for older writers. Fresh databases enforce it immediately. Never roll a fresh database back to a binary that writes the pointer before the design.
4. Build the special reset package with `bash deploy/publish.sh --adoption` after the locked restore. Only this option includes the EF script used by the one-time helper. From the unpacked, verified reset package on the restored instance, run `bash deploy/adopt-baseline.sh --verified-backup-and-schema tailorfolio` as the database operator with PostgreSQL 18 tools. Confirm the connection target first. It preserves the 3 catalog and 21 account entries and inserts one EF marker per context in the same transaction as the index and generated EF script. The next normal release installs the API grants. It never replays initial data. This helper is specific to the reset release.
5. Run normal deployment, check readiness with the API role, compare counts, stamps and publication state, then exercise login, a fork, restoration, revocation and queue processing. Repeat the validated procedure on the paused target only after the rehearsal passes. Resume services after checks pass. On failure keep writers paused. A failed transaction rolls back. After commit use compatible binaries or restore the verified backup before resuming writes.
