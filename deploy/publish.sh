#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../backend"
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
dotnet publish src/TailorFolio.Api -c Release --no-restore -p:UseAppHost=false -o "$out/api"
test -s "$out/api/TailorFolio.Mcp.dll"
test -s "$out/api/TailorFolio.Public.dll"
cp -R ../deploy "$out/"
# Only the one-time transition from a pre-reset installation needs an EF script.
if [[ ${1:-} == --adoption ]]; then
  export ConnectionStrings__TailorFolio='Host=localhost;Database=tailorfolio'
  : > "$out/deploy/migrate.sql"
  for context in CatalogContext AccountContext; do
    dotnet ef migrations script 0 --idempotent --no-transactions \
      --context "$context" --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api \
      --configuration Release --no-build -o "$out/$context.sql"
    echo "-- $context" >> "$out/deploy/migrate.sql"
    # Strip each EF script's optional UTF-8 BOM before concatenation.
    LC_ALL=C sed '1s/^\xEF\xBB\xBF//' "$out/$context.sql" >> "$out/deploy/migrate.sql"
    printf '\n' >> "$out/deploy/migrate.sql"
  done
fi
tar -czf ../server.tar.gz -C "$out" api deploy
