# Deploy TailorFolio on Linux

The [Verify TailorFolio workflow](../.github/workflows/verify.yml) builds and tests the application on GitHub. After **CI Passed**, a push to `main` or a manual run on `main` can deploy those same packages through SSH on port **222** by default. Pull requests never run the deployment job.

## First installation

1. Point `tailorfolio.saivineeth.com` to the server, including any AAAA record. Allow inbound HTTP and HTTPS on ports 80 and 443 and SSH from the GitHub runner.
2. Use a Linux x64 Debian or Ubuntu server with systemd, APT, Bash, tar, gzip, util-linux and key-based SSH access. The deployment needs root or passwordless sudo and outbound access to package mirrors, Microsoft and Let's Encrypt. No application packages or manual database commands are required.
3. In [Actions settings](https://github.com/saivineeth100/TailorFolio/settings/secrets/actions), configure the values below. Prefer a protected `production` environment restricted to `main`. The deployment key has administrative access. Review changes to the workflow and deployment scripts before merging.
4. Push to `main` or run [Verify TailorFolio](https://github.com/saivineeth100/TailorFolio/actions/workflows/verify.yml) on `main`. Both paths run setup, migrate, deploy and start the private queue worker without setup switches.
5. Check the **Deploy TailorFolio** job. It verifies the origin and checks public HTTPS from the GitHub runner.

| Actions setting | Value |
|---|---|
| Secret `SERVER_IP` | Server IP only |
| Secret `SSH_KEY` | Multiline private deployment key usable in batch mode |
| Secret or variable `SSH_USER` | Linux account that can run `sudo -n bash`, or root |
| Variable `SSH_PORT` | Defaults to 222. Set to 22 for a standard SSH server. |
| Variable `SSH_HOST_FINGERPRINT` | Trusted RSA SHA256 fingerprint for a replacement host. Defaults to the original production pin. |
| Variable `LETSENCRYPT_AGREE_TOS` | Set to `true` only after accepting the [subscriber agreement](https://letsencrypt.org/repository/). Allows Certbot to register a new account without email. Existing certificates or a registered account need no opt-in. |

Before login the runner verifies the server key against the pin and uses it for strict SSH verification. For a new server, run `ssh-keygen -E sha256 -lf /etc/ssh/ssh_host_rsa_key.pub` in a trusted server console and set the fingerprint variable. Never trust a key obtained over an unverified connection.

Setup uses `/usr/bin/dotnet` when it provides stable .NET and ASP.NET Core 11. Otherwise it installs the ASP.NET Core 11.0.1 runtime under `/opt/tailorfolio` and verifies the Microsoft archive against its pinned SHA-512 before extraction. Only TailorFolio uses the resulting `/opt/tailorfolio/dotnet` link. To patch the private runtime, update the version and both hashes in `runtime.sh` from [Microsoft release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/11.0/releases.json) and deploy again.

Setup installs missing Nginx, PostgreSQL, Certbot and supporting packages through APT. It starts the local cluster on port 5432 and uses peer authentication over the Unix socket. It checks actual Linux accounts and PostgreSQL logins on every deployment, including after a database reset. It creates missing restricted logins with `createuser`. Unmanaged name collisions and disabled or elevated logins stop deployment. EF creates the database when absent. Back up data separately.

## Public demo release

The public demo release enables the Studio admin to replace the homepage, supplies the PDF renderer and supports automatic measurement for new shares. Review these defaults before deploying to another site.

- The API reads [demo-api.conf](demo-api.conf). The homepage exception applies only to the seeded Studio administrator in TailorFolio Studio. Anyone with the published credentials can replace the homepage. To disable this exception set `Demo__PublishHomepage=false` in a systemd override environment file loaded after the release defaults.
- The API and worker read [demo-measurement.conf](demo-measurement.conf) with matching policy and automatic versions, 30 days for details and 90 days for aggregates, subject to earlier expiry. Keep the retention worker running. The operator file `/etc/tailorfolio-measurement.conf` takes precedence for both services. Set `Measurement__AutomaticPolicyVersion=0` to require explicit opt-in or `Measurement__RetentionAvailable=false` to disable collection. Restart the API and worker after changes. Existing links keep the settings chosen at creation.
- [package-renderer.sh](package-renderer.sh) packages the pinned Linux x64 Node binary, headless Chromium, locked runtime dependencies, print assets and published .NET render worker. Setup installs `libatomic1` for Node, Poppler and browser libraries. [check-renderer.sh](check-renderer.sh) checks that Node starts and renders a synthetic resume as the API user before migration and activation. Failure leaves the current release selected. Keep the private `/var/lib/tailorfolio-pdf` directory (mode 0700) and the API key ring across releases and backups. Only `site/` is public. Check free space for the renderer and stored PDFs. Local `/etc/tailorfolio-render.conf` settings override bundled paths.
- Both service units follow the current release symlink. Switching back to a release without these files restores its previous feature defaults. Remove any obsolete operator overrides separately. A downgrade can interrupt tracked links. Preserve compatible binaries and the staging directory for active shares.

## Routing and verification

Only `/etc/nginx/sites-enabled/zz-tailorfolio` is installed for this site. The server blocks use the exact hostname and their own ACME webroot and certificate. Setup runs `nginx -t` before graceful reloads. Unchanged site files skip the reload. Setup also records the public origin for distribution redirects in the installed service unit. One native service, `tailorfolio.service`, listens on `127.0.0.1:15101`. The print archive includes its own Node.js runtime. The server requires no global Node.js installation or Docker.

| HTTPS path | Expected result |
|---|---|
| [Public resume](https://tailorfolio.saivineeth.com/) | Anonymous homepage in the same Angular build as the workspace |
| `/r/{reference}` and `/viewer/{reference}` | Hosted web and PDF pages. Document and PDF requests require an active share. |
| `/viewer/{reference}/file` and `/viewer/{reference}/download` | Authorized inline ranges and the separate optional attachment |
| [Editor](https://tailorfolio.saivineeth.com/admin/editor/) | Workspace checks for the `User` role |
| [Administration](https://tailorfolio.saivineeth.com/admin/) | Workspace checks for the `Admin` role |
| [Users](https://tailorfolio.saivineeth.com/admin/users/) | Admin-only account status and role changes |
| `GET /v1/access/editor` and `GET /v1/access/admin` | 401 without an owner session, 403 without the role, 204 with the role |
| `GET /l/pdf/{host}/{ticket}` | Resolves a protected PDF annotation and counts eligible online requests |
| `GET /l/{reference}` | Temporary redirect for an active approved link occurrence |
| `GET /health/live` | 204 with no body |
| `GET /v1/designs?kind=component` | 401 without a valid owner cookie |
| `POST /mcp` and `POST /mcp/` | 401 without a valid bearer token, 403 without an effective grant |
| `GET /.well-known/oauth-protected-resource/mcp` with or without a final slash | 200 with the same OAuth metadata on both paths, or 503 when MCP authorization is disabled |

The site package contains one Angular index. Nginx serves it at the root, each workspace bookmark and both hosted routes. During rollback it can still serve the previous admin index.

Each deployment installs the hosted page routes, PDF worker MIME type and redirect route with capability logging disabled. CI checks the authenticated profile against disposable PostgreSQL.

The browser and Nginx allow 90 seconds for PDF preparation, including the 75-second broker window. Ordinary workspace requests still time out in the client after 20 seconds.

The service unit sets `DistributionLinks__Origin=https://tailorfolio.saivineeth.com`. Keep this hostname and the ASP.NET Data Protection key ring stable for existing PDF links. PDF link measurement requires a matching automatic policy version, the PdfLinkRequests migration and refreshed API and worker permissions. Expiry and withdrawal disable the corresponding PDF redirects. See the [measurement guide](../docs/DEVELOPMENT.md#pdf-link-requests) for opt-out behavior and rollback limits.

## Updates and recovery

Pending migrations apply automatically. Before the first deployment of the reset on an existing database follow [baseline adoption](#baseline-adoption). Review the EF migrations, permission scripts and backups before merging. Split incompatible changes across releases.

Under the deployment lock, [release.sh](release.sh) runs the staged host with `--migrate-only` as local `postgres`. This invokes the same EF initialization as HTTP startup, verifies the heading component and User role, then exits without opening a port. The normal package contains compiled migrations. EF creates the database if missing and applies pending catalog and account migrations in order, including their initial data. Each context commits separately. A failure stops activation. Review the error and retry after fixing it. Earlier committed migrations remain in place.

The systemd web service uses the restricted API login. It reads both histories on startup and needs no DDL privileges on a current database. Never run the HTTP server as the migration administrator. The worker skips startup migration entirely.

[API access](api-access.sql) is the single privilege list for the combined PostgreSQL database. Run by the release as `postgres`, it reconciles direct access to listed tables and columns in one transaction. Under `tailorfolio_api` it checks effective privileges and forced row security without reading owner data. Unexpected access inherited from another role stops activation. Update the list when access changes. The worker has its own restricted views and privileges. The API can insert raw web page requests for a current share through its row policy, and can update only the visibility and pixel timestamps for the current web navigation. The worker can read the expiry column and delete expired request rows. The restricted replay read includes the stored web session ID and original observation time. Web link intake can resolve only the requested direct slot under an active measurement share and insert its observation. The worker can delete expired link details. The API can insert PDF viewer starts and explicit download requests only for the current staged artifact. The worker can delete expired viewer starts, their page observations, and download requests.

After web activation the release installs or repairs the worker and checks a completed batch and access to both views. A failed check fails the deployment job while leaving the new web release active.

CD serializes deployments, rejects stale commits, checks database access, switches `/opt/tailorfolio/current` and restarts the API. A failed origin check switches back to the previous release. A failed initial release stops the service. No database changes are reversed.

Inspect `sudo journalctl -u tailorfolio.service -n 100` and `sudo nginx -t` on failure. For a manual rollback, pause deployments, inspect `readlink -f /opt/tailorfolio/current` and `ls -lt /opt/tailorfolio/releases`, and select a compatible, previously successful directory. Replace `release-XXXXXXXX` below with its actual name.

```bash
cd /opt/tailorfolio
sudo ln -s /opt/tailorfolio/releases/release-XXXXXXXX .rollback
sudo mv -Tf .rollback current
sudo systemctl restart tailorfolio.service
curl -fsS --resolve tailorfolio.saivineeth.com:443:127.0.0.1 https://tailorfolio.saivineeth.com/health/live
```

### Account setup and rollback

Before activating the account API, configure a root-only `/etc/tailorfolio-mail.conf` with systemd environment entries for `Mail__Host`, `Mail__Port` (default 587), `Mail__From` and optional `Mail__User` and `Mail__Password`. Use an SMTP relay with STARTTLS. The deployment applies migrations before the restricted API starts. Keep migration credentials separate from the runtime role.

The [C# Identity seed](../backend/src/TailorFolio.Persistence/Seeding/DemoUserSeed.cs) installs the [shared User account](../README.md#sign-in-to-the-editor) and one workspace with InitialAccount. The database restricts its role. Never grant this identity administrator access.

Back up PostgreSQL before applying PermissionRoles. Deploy the matching API, editor and `api-access.sql` together. The migration widens member role names and adds scoped definitions, assignments and history. A downgrade loses that history, narrows role names to 12 characters and removes per-resume restrictions. Stop writes and restore a matching database and application backup for rollback. Do not run old binaries against active overrides.

Back up the database before applying WorkspaceDeletion. Apply the matching `api-access.sql` after the migration. Deletion records `DeletedAt` and revokes links while retaining the underlying records. Older binaries and removing the column can make deleted workspaces visible again. For rollback, stop writes and restore a consistent backup with its matching access policies and binaries.

The WorkspaceMembership migration preserves personal spaces and adds a separate TailorFolio Studio with [four public demo roles](../README.md#try-the-public-demo). Apply the accompanying `api-access.sql` grants before starting the restricted API. A studio admin has no site-wide role. The [public demo release](#public-demo-release) opts into the Studio homepage exception. Other installations must explicitly enable it. Site admins can also publish from workspaces they administer.

Back up the database before migrating. To roll back after use, restore the backup. A schema downgrade drops memberships and studio data and cannot restore the old unique owner index while a user owns multiple workspaces.

Keep recovery disabled for all public logins. Revoke its sessions before retiring it. Never reuse the public password for a private account.

### Seed private accounts

Run this optional command once after migrations, before assigning the first administrator. The operator must verify ownership of both private email addresses first. The command marks these addresses confirmed. Use two new addresses and different passwords of at least 16 characters matching the Identity password policy. The first account receives Admin and User so it can edit and publish its own resume. The second receives only User. Each starts with a separate empty workspace. Existing demo drafts remain in the demo workspace.

On the server, use Bash with tracing disabled. The command reads four lines from standard input. Keep the passwords out of source control and command arguments.

```bash
(
  set -e
  set +x
  cd /opt/tailorfolio/current/api
  sudo -v
  read -r -p 'Verified admin email: ' admin_email
  read -rs -p 'Admin password: ' admin_password
  echo
  read -r -p 'Verified editor email: ' editor_email
  read -rs -p 'Editor password: ' editor_password
  echo
  printf '%s\n' "$admin_email" "$admin_password" "$editor_email" "$editor_password" |
    sudo -n -u postgres env 'ConnectionStrings__Operator=Host=/var/run/postgresql;Database=tailorfolio;Username=postgres' \
      /opt/tailorfolio/dotnet TailorFolio.Api.dll --seed-accounts
)
```

The command rejects existing administrators, duplicate accounts and invalid credentials. Both accounts are created together or neither is created. Rerunning never resets passwords. For an existing administrator, use **Users & roles** to manage registered users. The demo password change applies once through the UpdateDemoPassword migration.

### Promote an existing account instead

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

The first deployment creates the service account, restricted peer login, scheduling views and systemd units. Subsequent deployments restore missing resources and enable the timer. Matching units identify installations from earlier releases. New installations refuse unrelated worker identities, views and state directories.

On failure inspect `systemctl status tailorfolio-worker.timer`, `journalctl -u tailorfolio-worker.service -n 10`, the [database grants](worker.sql) and installed units. The release retries readiness while the timer runs. A disabled login or unexpected view owner blocks repair. Run the workflow again after resolving conflicts. Deleted jobs and documents require a backup.

The service uses the current API binary in a separate process with no HTTP listener, mail settings or web credentials. Each invocation handles up to 100 due owner/client scopes. The timer waits five seconds after each run. Inspect journal counts for depth, oldest unfinished age, expired leases, cumulative terminal failures and activations. Investigate increasing age, repeated expiries or increases in failures. Check PostgreSQL access and available disk space before restarting. A terminal failure needs operator review. Never reset a lease or expose a staged file to recover work.

Keep /var/lib/tailorfolio-worker on persistent local storage outside all document roots. The directory is private to the worker (0700). Back it up with the database. This single-host adapter stores immutable print-defaults manifests, not PDFs. Only a ready Work.Result selects an output. Hourly cleanup deletes losing attempts for terminal jobs. Missing decisions retain files for investigation.

Pause deployments before disabling the worker. Before rollback to a release without queue support, stop and disable the timer and stop the service. Preserve the private directory and Work rows. To withdraw access, stop and disable the timer first, then disable login for tailorfolio_worker and revoke its grants. Drop worker_finished and worker_schedule before downgrading the Operations schema.

The worker reads pending link metadata and the restricted worker_measurement_links view, which exposes current opaque scope and retention fields. The worker promotes eligible pending rows and discards stale pending rows. Store shared measurement settings in the optional `/etc/tailorfolio-measurement.conf` loaded by both services.

The worker also appends versioned engagement decisions for retained web navigations and processed links. It reads only the opaque event keys and timing fields needed for classification, and raw detail expiry removes the associated history. Reapply the target release's grants when downgrading the classification schema.

The API role reads only the report columns it needs from retained measurement and classification tables. Owner row policies and revision filters constrain those reads before aggregation.

For a database downgrade that removes the link queue, stop API intake and the worker first. Drain or discard rows still marked `Pending` in `WebLinkRequests` before running the downgrade. The migration checks for pending rows and removes the worker view and dependent access policies before removing their schema dependencies. Reapply the target release's grants before restarting it.

## B04 profile storage and B05 matching context

InitialAccount includes ProfileRecords, ProfileVersions and ProfileFields with forced workspace isolation and composite foreign keys. JobVersions, EvidenceVersions, VocabularyVersions, TagTerms and TagLinks use owner policies with API read and append access. Workers and public delivery receive no profile access.

Preserve profile revisions and retry keys together during recovery.

## I03 client grants

Review ClientGrants and DraftProposals in InitialAccount. Confirm forced row security and restricted grants before enabling delegated access. Only the API role can read and insert ClientGrants and update Version and Revoked. Workers receive no grant access. Readiness also checks access to component versions, draft designs, placements and the active design pointer.

The service enables [local OpenIddict authorization](../docs/DEVELOPMENT.md#mcp-authorization-and-consent-i07b)
at `https://tailorfolio.saivineeth.com/`. Both `/mcp` and `/mcp/` use the canonical audience
`https://tailorfolio.saivineeth.com/mcp`. Nginx forwards the public host and TLS scheme and
suppresses OAuth access logs. Only the local proxy is trusted to forward HTTPS.
The release applies McpAuthorization and grants the API access to OpenIddict storage before activation.
Check both protected resource aliases, the advertised authorization server and its public keys.
A plain bearer challenge and HTTP 503 on the metadata path indicate disabled discovery.

Use OAuth with automatic client registration. The default exact web callbacks are
`https://chatgpt.com/connector_platform_oauth_redirect` and `https://claude.ai/api/mcp/auth_callback`.
For Gemini or a connection-specific callback, put the exact provider-supplied HTTPS URL in
`Mcp__RedirectUris__0` in `/etc/tailorfolio-oauth.conf`. Increment the index for additional callbacks.
Restart the service after changes. Use a synthetic workspace for live checks. Keep the client ID
and secret private. Owners can review and revoke access at `/oauth/connections`.

MCP Inspector can register its public native callback at `http://127.0.0.1:6274/oauth/callback`.
Use the same computer for the browser and Inspector. The MCP server and OAuth endpoints still
require HTTPS. An initial HTTP 401 challenge followed by two HTTP 200 metadata responses is
expected. If registration returns `invalid_redirect_uri`, compare the exact callback with the
allowed values before retrying.

If ChatGPT closes the popup and still shows Connect, retry once with `catalog.read offline_access`
and check the service log around that time.

```sh
sudo journalctl -u tailorfolio.service --since '10 minutes ago' --grep 'MCP connection' --no-pager
```

Look for authorization HTTP 302 without an OAuth error, token HTTP 200 and then an MCP request.
A missing stage helps locate where the flow stopped. HTTP 200 alone does not confirm a successful
tool call. Share only the stage, status and error label. Keep callback URLs with query strings,
request bodies, tokens and raw network exports private.

The service creates separate RSA signing and encryption keys in `/var/lib/tailorfolio/oauth` with
mode 0600. Preserve this private directory across releases. Protect backups like database
credentials. Losing or replacing the keys invalidates active tokens and requires reconnecting.
To use an external authority set `Mcp__LocalIssuer=false` and override `Mcp__Issuer` in the same
file. To disable delegated access also clear the issuer and resource. Verify grants before
changing issuer or restoring a database. Keep the database when rolling back binaries.
Block MCP access before reverting to a build without live checks. Rolling back McpAuthorization
drops registrations and tokens. Revoke obsolete workspace grants separately.

## Publish the homepage resume

A fresh installation has no default resume. The homepage displays "No resume has been published." until an administrator selects a revision. The `PublishOnlyApprovedResumes` migration clears any existing homepage selection once, including an administrator's previous selection. Drafts and approved revisions remain available for publication.

The root page reads the stored recipient bundle at `GET /v1/public/resume`, which returns HTTP 404 when the homepage is empty. The release applies migrations and reconciles `deploy/api-access.sql` before starting the API. The runtime database role has read access to the publication and can call the restricted publication function.

Sign in with both Admin and User roles and open any resume you own. In an empty workspace you can use **Add sample resumes** and open either draft. Save any design changes, then choose **Review and sharing**, **Review saved draft** and **Approve and save revision**. You can also select an existing revision from history. In **Public homepage**, below revision history, choose **Set as default resume** and confirm **Publish revision N**. Anyone can see the recipient content, including visible contact details. Draft edits stay private. To roll back, publish a previous revision. If someone else changes the homepage during confirmation, refresh the status and review the current publication before retrying. The original `demo@user.com` editor cannot publish. If an administrator just granted the Admin role in **Users & roles**, sign out and back in to refresh the session.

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
