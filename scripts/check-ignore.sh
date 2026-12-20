#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
for path in .env .env.local developer.pfx backend/appsettings.Local.json \
  backend/src/TailorFolio.Api/bin/debug.dll backend/src/TailorFolio.Api/obj/project.assets.json \
  backend/TestResults/example.trx frontend/node_modules/package/index.js \
  frontend/dist/editor/index.html frontend/.angular/cache/test frontend/coverage/results.json; do
  git check-ignore -q --no-index "$path" || { echo "Missing ignore rule for $path"; exit 1; }
done
for path in backend/.config/dotnet-tools.json backend/src/TailorFolio.Api/packages.lock.json \
  backend/src/TailorFolio.Persistence/Catalog/Migrations/InitialCatalog.cs \
  frontend/package-lock.json frontend/projects/editor/src/app/app.ts; do
  if git check-ignore -q --no-index "$path"; then echo "Unexpected ignore rule for $path"; exit 1; fi
done
if git ls-files -ci --exclude-standard | grep .; then
  echo 'Tracked files match ignore rules.'
  exit 1
fi
echo 'Git excludes generated output and keeps source, migrations and lockfiles.'
