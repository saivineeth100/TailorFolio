#!/usr/bin/env bash
# One-time operator step for the combined database. See README before running.
set -euo pipefail
umask 077
cd "$(dirname "$0")"
[[ $# == 2 && $1 == --verified-backup-and-schema && -n $2 && -s migrate.sql ]] || {
  echo "Run from the verified server package after the backup and schema comparison in deploy/README.md." >&2
  exit 2
}
database=$2
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT

# Read both history tables without issuing application queries. Reject partial,
# unknown, already adopted and mixed installations before preparing any writes.
history() {
  pg_dump --dbname="$database" --strict-names --data-only --table="public.\"$1\"" |
    awk '/^COPY / {records=1; next} /^\\\./ {records=0} records {print $1}' | LC_ALL=C sort
}
history __EFMigrationsHistory > "$stage/catalog"
history __AccountMigrations > "$stage/account"
diff -u - "$stage/catalog" <<'CATALOG'
20261220004007_InitialCatalog
20261226034328_BuiltInCatalog
20261226040820_RecordComponentCatalog
CATALOG
diff -u - "$stage/account" <<'ACCOUNT'
20261222015153_Accounts
20261222025941_Operations
20261222050902_PublicEditor
20261222063306_ProfileRecords
20261222105831_MatchingContext
20261222171057_ClientGrants
20261226025311_IndependentDrafts
20261226031023_DraftEditing
20261226090634_DemoLogin
20261226095024_DesignPersistence
20261226134911_DesignStudioLibrary
20261226214850_ResumeRevisions
20261226230913_PublishedHomepage
20261227052357_ResumeDistributions
20261227071723_DistributionPdf
20261227073243_PrivatePdfExports
20261227131217_DistributionLinks
20261227222818_PublicResumePresentation
20261227235414_DraftProposals
20261228000920_HomepageDefault
20261228053421_DelegatedDraftReceipts
ACCOUNT

# Reuse only the provider-generated index and two history inserts. Reject any
# other package version. Keep old markers for recovery with the previous release.
grep -F 'CREATE INDEX "IX_Drafts_WorkspaceId_Id_DesignVersion"' migrate.sql > "$stage/adopt"
awk '/INSERT INTO "__/ {print; getline; print}' migrate.sql >> "$stage/adopt"
[[ $(wc -l < "$stage/adopt") == 5 ]]
grep -Fq "VALUES ('20261228053125_InitialCatalog', '11.0.1');" "$stage/adopt"
grep -Fq "VALUES ('20261228111305_InitialAccount', '11.0.1');" "$stage/adopt"
psql -X -v ON_ERROR_STOP=1 --single-transaction --dbname="$database" --file="$stage/adopt" --file=migrate.sql
