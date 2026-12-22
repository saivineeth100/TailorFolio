#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../backend"
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
dotnet publish src/TailorFolio.Api -c Release --no-restore -p:UseAppHost=false -o "$out/api"
test -s "$out/api/TailorFolio.Mcp.dll"
test -s "$out/api/TailorFolio.Public.dll"
# Only explicit setup applies these reviewed migrations.
ConnectionStrings__TailorFolio='Host=localhost;Database=tailorfolio' \
  dotnet ef migrations script 0 20261220004007_InitialCatalog --idempotent \
    --context CatalogContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api \
    --configuration Release --no-build -o "$out/catalog.sql"
cp -R ../deploy "$out/"
ConnectionStrings__TailorFolio='Host=localhost;Database=tailorfolio' \
  dotnet ef migrations script 0 20261222105831_MatchingContext --idempotent \
    --context AccountContext --project src/TailorFolio.Persistence --startup-project src/TailorFolio.Api \
    --configuration Release --no-build -o "$out/deploy/accounts.sql"
tar -czf ../server.tar.gz -C "$out" .
