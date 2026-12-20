#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../backend"

# Allocate an isolated, local-only database. Never migrate the caller's configured database.
image=postgres:18-alpine@sha256:8b91ad9fee480dd9c050dd82285299bd6922db2a7cf19afb00fdb936ec561ce5
export POSTGRES_PASSWORD
POSTGRES_PASSWORD=$(openssl rand -hex 24)
db=$(docker run -d --rm -e POSTGRES_PASSWORD -e POSTGRES_DB=tailorfolio_test -p 127.0.0.1::5432 "$image")
trap 'docker stop -t 2 "$db" >/dev/null' EXIT
port=$(docker port "$db" 5432/tcp | sed 's/.*://')
export ConnectionStrings__TailorFolio="Host=127.0.0.1;Port=$port;Database=tailorfolio_test;Username=postgres;Password=$POSTGRES_PASSWORD"
for attempt in {1..60}; do
  if docker exec "$db" pg_isready -h 127.0.0.1 -U postgres -d tailorfolio_test -q; then break; fi
  sleep 1
done
docker exec "$db" pg_isready -h 127.0.0.1 -U postgres -d tailorfolio_test
ef=(--project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api --context CatalogContext --no-build)
dotnet ef database update "${ef[@]}"
dotnet ef migrations has-pending-model-changes "${ef[@]}"
mkdir -p TestResults
results=$(mktemp -d "$PWD/TestResults/run.XXXXXXXX")
export DOTNET_COVERAGE_TELEMETRY_OPTOUT=1
dotnet tool run dotnet-coverage collect --settings ../scripts/dotnet-coverage.xml \
  --output-format cobertura --output "$results/coverage.xml" \
  dotnet test --no-build --logger trx --results-directory "$results"
python3 ../scripts/check-results.py "$results"
