#!/usr/bin/env bash
# Exercise the published host with release migrations and grants against an isolated PostgreSQL 18.
set -euo pipefail
umask 077
repository=$PWD
homepage=$(realpath fixtures/homepage-v1.json)
delivery=${1:-}
if [[ -n $delivery && $delivery != --delivery ]]; then exit 2; fi
stage=$(mktemp -d)
cleanup() {
  if [[ -n ${host_pid:-} ]]; then kill "$host_pid" || true; wait "$host_pid" || true; fi
  if [[ -n ${database:-} ]]; then docker stop "$database" >/dev/null; fi
  rm -rf "$stage"
}
trap cleanup EXIT
tar -xzf server.tar.gz -C "$stage"
cd "$stage"
password=$(openssl rand -hex 24)
admin_password=$(openssl rand -hex 24)
database=$(docker run -d --rm -p 127.0.0.1::5432 -e POSTGRES_PASSWORD="$admin_password" \
  postgres@sha256:8b91ad9fee480dd9c050dd82285299bd6922db2a7cf19afb00fdb936ec561ce5)
for attempt in {1..60}; do
  if docker exec "$database" pg_isready -q -h 127.0.0.1 -U postgres; then break; fi
  sleep 1
done
sql() { docker exec -i "$database" psql -Xq -v ON_ERROR_STOP=1 -U "$1" -d tailorfolio "${@:2}"; }
check_schema() { sql tailorfolio_api < deploy/api-access.sql; }
expect_failure() {
  if check_schema 2>failure; then echo "Unexpected schema success: $1" >&2; exit 1; fi
  grep -Fq "$1" failure
}
source deploy/release.sh
source deploy/identity.sh
postgres_tool() { docker exec -i -u postgres "$database" "$@"; }
port=$(docker port "$database" 5432/tcp | cut -d: -f2)
connection="Host=127.0.0.1;Port=$port;Database=tailorfolio"
migrate() {
  HOME="$stage" ConnectionStrings__TailorFolio="$connection;Username=postgres;Password=$admin_password" \
    dotnet api/TailorFolio.Api.dll --migrate-only
}

# Only the postgres maintenance database exists. Startup creates the application
# database and both histories. A grant failure must leave the schema safe to retry.
migrate
if apply_grants sql postgres 2>failure; then exit 1; fi
grep -Fq 'Expected a restricted API login' failure
ensure_login tailorfolio_api
ensure_login tailorfolio_api
sql postgres <<< 'ALTER ROLE tailorfolio_api NOLOGIN;'
ensure_login tailorfolio_api
if apply_grants sql postgres 2>failure; then exit 1; fi
grep -Fq 'Expected a restricted API login' failure
sql postgres <<< "ALTER ROLE tailorfolio_api LOGIN PASSWORD '$password';"
migrate
apply_grants sql postgres
check_schema
sql postgres <<< 'REVOKE EXECUTE ON FUNCTION public.publish_homepage(uuid,uuid,uuid,uuid) FROM tailorfolio_api;'
expect_failure 'Missing homepage publication grant'
apply_grants sql postgres
check_schema
sql postgres <<< 'REVOKE INSERT ON "TagLinks" FROM tailorfolio_api;'
expect_failure TagLinks
apply_grants sql postgres
check_schema
sql postgres <<< 'ALTER TABLE "ProfileFields" NO FORCE ROW LEVEL SECURITY;'
expect_failure ProfileFields
sql postgres <<< 'ALTER TABLE "ProfileFields" FORCE ROW LEVEL SECURITY;'
check_schema

sql postgres <<< 'REVOKE UPDATE ("Position") ON "DraftFields" FROM tailorfolio_api;'
expect_failure DraftFields
apply_grants sql postgres
check_schema

sql postgres <<< 'GRANT UPDATE ON "CustomComponentVersions" TO tailorfolio_api;'
expect_failure CustomComponentVersions
apply_grants sql postgres
check_schema

sql postgres <<< 'REVOKE UPDATE ("CollectionVersion") ON "ResumeDistributions" FROM tailorfolio_api;'
expect_failure CollectionVersion
apply_grants sql postgres
check_schema

runtime="$connection;Password=$password"
# A database reset leaves the cluster login intact. Restore both views and grants.
ensure_login tailorfolio_worker
ensure_login tailorfolio_worker
sql postgres <<< "ALTER ROLE tailorfolio_worker PASSWORD '$password';"
sql postgres < deploy/worker.sql
check_worker_access() {
  ConnectionStrings__Worker="$runtime;Username=tailorfolio_worker" dotnet api/TailorFolio.Api.dll --check-worker
}
check_worker_access
sql postgres <<< 'REVOKE SELECT ON worker_finished FROM tailorfolio_worker;'
if check_worker_access 2>failure; then exit 1; fi
sql postgres <<< 'DROP VIEW worker_schedule; REVOKE SELECT ON "Receipts" FROM tailorfolio_worker;'
sql postgres < deploy/worker.sql
sql postgres < deploy/worker.sql
check_worker_access
sql tailorfolio_worker <<< 'SELECT 1 FROM "Receipts" LIMIT 0;'
sql postgres <<< 'ALTER ROLE tailorfolio_worker NOLOGIN;'
if sql postgres < deploy/worker.sql 2>failure; then exit 1; fi
grep -Fq 'Expected a restricted worker login' failure
sql postgres <<< 'ALTER ROLE tailorfolio_worker LOGIN;'
mkdir objects
STATE_DIRECTORY="$stage/objects" ConnectionStrings__Worker="$runtime;Username=tailorfolio_worker" \
  dotnet api/TailorFolio.Api.dll --queue-once

# Use the public synthetic editor only on this disposable loopback instance.
pdf_env=()
if [[ $delivery == --delivery ]]; then
  mkdir -m 0700 "$stage/pdf"
  pdf_env=(
    "SharePdf__Host=$(command -v dotnet)"
    "SharePdf__Worker=$repository/backend/src/TailorFolio.RenderWorker/bin/Debug/net11.0/TailorFolio.RenderWorker.dll"
    "SharePdf__Stage=$stage/pdf"
    "SharePdf__Node=$(command -v node)"
    "SharePdf__Script=$repository/frontend/render-pdf.mjs"
    "SharePdf__Assets=$repository/frontend/dist/print-worker/browser"
    "DistributionLinks__Origin=https://delivery.example.test"
  )
fi
env "${pdf_env[@]}" HOME="$stage" ConnectionStrings__TailorFolio="$runtime;Username=tailorfolio_api" \
  dotnet api/TailorFolio.Api.dll --urls http://127.0.0.1:0 >host.log 2>&1 &
host_pid=$!
for attempt in {1..60}; do
  kill -0 "$host_pid"
  url=$(sed -n 's/.*Now listening on: \(http:\/\/127\.0\.0\.1:[0-9]*\)$/\1/p' host.log)
  if [[ -n $url ]]; then break; fi
  sleep 1
done
test -n "$url"
# Curl also accepts Secure cookies on localhost in older runner images.
url=${url/127.0.0.1/localhost}
request() { curl -q -4 -fsS --noproxy '*' --max-time 10 -b cookies -c cookies "$url/v1/$1" "${@:2}"; }
token=$(request auth/csrf | jq -er .token)
request auth/login -H "X-CSRF-TOKEN: $token" \
  --json '{"email":"demo@user.com","password":"Demo@123456"}' >/dev/null
workspace=$(request workspaces/current | jq -er .id)
request "workspaces/$workspace/profile" | jq -e '.entries == []' >/dev/null
token=$(request auth/csrf | jq -er .token)
resumes="workspaces/$workspace/resumes"
draft=$(request "$resumes" -H "X-CSRF-TOKEN: $token" --json \
  '{"requestId":"7304ebb2-5524-4c2f-a058-e2e24408c3ae","title":"Test draft","selections":[],"originalText":["Opening","Middle","Closing"]}' | jq -er .id)
commands=$(request "$resumes/$draft" | jq -ce \
  '{requestId:"fbb022e2-bbee-4f1e-b0cb-88451a27a4a3",expectedVersion:1,commands:[],itemOrder:(.fields | map(.target.item.value) | reverse)}')
for attempt in 1 2; do
  request "$resumes/$draft/commands" -H "X-CSRF-TOKEN: $token" --json "$commands" | jq -e '.version == 2' >/dev/null
done
request "$resumes/$draft" | jq -e '.draft.version == 2 and ([.fields[].baseText] == ["Closing", "Middle", "Opening"])' >/dev/null
studio="workspaces/$workspace/design-studio"
request "$studio/library" | jq -e '
  (.templates | map([.id, .version]) | sort) == [
    ["credentials-first", 3],
    ["graduate", 3],
    ["impact-first", 3],
    ["professional", 3],
    ["research", 3],
    ["sequential-columns", 2],
    ["sidebar", 2],
    ["single-column", 2],
    ["technical-portfolio", 3]
  ]' >/dev/null
candidate=$(request "$studio/drafts/$draft" | jq -ce '{expectedVersion:.reference.draftVersion,design}')
request "$studio/drafts/$draft/preview" -H "X-CSRF-TOKEN: $token" --json "$candidate" |
  jq -e '([.owner.root | .. | objects | .text? // empty] == ["Closing", "Middle", "Opening"])' >/dev/null
request "$resumes/$draft/design" -H "X-CSRF-TOKEN: $token" --json \
  "$(jq -c '. + {requestId:"50902c25-1bfa-442e-950b-46d8603e36e2"}' <<< "$candidate")" >/dev/null
revisions="$resumes/$draft/revisions"
freeze=$(request "$revisions/review" -H "X-CSRF-TOKEN: $token" --json '{}' | jq -ce \
  '{requestId:"c5089574-3373-4f09-b6db-c5e647734c0c",expectedDraftVersion:.reference.draftVersion,expectedDesignVersion:.reference.version,approval} | select(.approval != null)')
revision=$(request "$revisions" -H "X-CSRF-TOKEN: $token" --json "$freeze" | jq -er .id)
request "$revisions/$revision/recipient" |
  jq -e '.formatVersion == 1 and ([.document.root | .. | objects | .text? // empty] == ["Closing", "Middle", "Opening"])' >/dev/null
echo 'Verified first startup, grant rollback, migration replay, grant repair, schema rejection, worker batch, draft writes and revision freeze.'
if [[ $delivery == --delivery ]]; then
  browser_home=$(mktemp -d "$stage/browser.XXXXXXXX")
  env -i PATH="$PATH" HOME="$browser_home" TMPDIR="$browser_home" LC_ALL=C.UTF-8 \
    DELIVERY_ORIGIN="$url" DELIVERY_WORKSPACE="$workspace" DELIVERY_CSRF="$token" \
    DELIVERY_STAGE="$stage/pdf" node --test "$repository/frontend/check-delivery.mjs"
fi


public_resume() { curl -q -4 -fsS --noproxy '*' --max-time 10 "$url/v1/public/resume"; }
public_resume | jq -e --slurpfile expected "$homepage" '. == $expected[0]' >/dev/null
public_resume | jq -e '
  ([keys[]] == ["document", "formatVersion"]) and .formatVersion == 1 and
  (.document.root.children[0].children as $sections |
    ($sections[0].role == "Header" and $sections[0].children[0].text == "Sai Vineeth Tallapudi") and
    ($sections[0].children[3].children | map(.text) == ["Accounting Companion", "GitHub", "LinkedIn"]) and
    ($sections[2].children | map(.role) == ["Column", "Sidebar"]))
' >/dev/null
owner=$(request auth/session | jq -er .userId)
operator_command() {
  HOME="$stage" ConnectionStrings__Operator="$connection;Username=postgres;Password=$admin_password" \
    dotnet api/TailorFolio.Api.dll "$@"
}
if operator_command --bootstrap-admin "$owner" >admin.log; then exit 1; fi
grep -Fxq 'Allowed=False' admin.log
if operator_command --publish-homepage "$owner" "$revision" >publication.log 2>&1; then
  echo 'The shared demo account must never publish to the site root.' >&2
  exit 1
fi
grep -Fq 'Homepage publication failed' publication.log

# Transfer this synthetic fixture to a distinct test owner to exercise the operator workflow.
publisher='d8c692db-1678-4b70-8a9e-99ce98481651'
sql postgres -v publisher="$publisher" -v workspace="$workspace" <<'SQL'
INSERT INTO "AspNetUsers" ("Id", "Email", "EmailConfirmed", "PhoneNumberConfirmed",
    "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
VALUES (:'publisher', 'publisher@example.test', true, false, false, false, 0);
UPDATE "Workspaces" SET "OwnerId" = :'publisher' WHERE "Id" = :'workspace'::uuid;
SQL
operator_command --bootstrap-admin "$publisher" | grep -Fx 'Allowed=True'
if operator_command --bootstrap-admin "$publisher" >admin.log; then exit 1; fi
grep -Fxq 'Allowed=False' admin.log
[[ $(sql postgres -Atc 'SELECT count(*) FROM "RoleChanges"') == 3 ]]
if operator_command --publish-homepage "$workspace" "$revision"; then exit 1; fi
public_resume | jq -e --slurpfile expected "$homepage" '. == $expected[0]' >/dev/null
operator_command --publish-homepage "$publisher" "$revision"
publication=$(sql postgres -Atc 'SELECT "PublicationId" FROM "PublishedResume"')
[[ -n $publication && $(sql postgres -Atc 'SELECT "RevisionId" FROM "PublishedResume"') == "$revision" ]]
public_resume | jq -e '
  ([keys[]] == ["document", "formatVersion"]) and
  ([.document.root | .. | objects | .text? // empty] == ["Closing", "Middle", "Opening"])' >/dev/null
operator_command --withdraw-homepage
operator_command --publish-homepage "$publisher" "$revision"
replacement=$(sql postgres -Atc 'SELECT "PublicationId" FROM "PublishedResume"')
[[ -n $replacement && $replacement != "$publication" ]]
public_resume | jq -e '[.document.root | .. | objects | .text? // empty] == ["Closing", "Middle", "Opening"]' >/dev/null
operator_command --withdraw-homepage
migrate
[[ $(curl -q -4 -sS --noproxy '*' --max-time 10 -o /dev/null -w '%{http_code}' "$url/v1/public/resume") == 404 ]]
echo 'Verified admin bootstrap, refusal audit, publication, demo exclusion, replacement and withdrawal.'
