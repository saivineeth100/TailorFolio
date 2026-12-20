#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export CI=true NG_CLI_ANALYTICS=false DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_USE_MSBUILD_SERVER=0
scripts/check-ignore.sh
python3 scripts/check-backend.py
(
  cd backend
  dotnet tool restore
  dotnet restore --locked-mode
  dotnet build --no-restore -m:2
  dotnet format --verify-no-changes --no-restore
)
scripts/test-backend.sh

cd frontend
npm ci
node check-boundaries.mjs
npx --no-install prettier --check projects/*/src styles.scss check-boundaries.mjs
for project in core ui-kit resume-components design-studio editor recipient; do
  npx --no-install ng build "$project"
  npx --no-install ng test "$project" --watch=false
done
