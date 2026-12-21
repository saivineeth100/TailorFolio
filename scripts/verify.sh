#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export CI=true NG_CLI_ANALYTICS=false DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_USE_MSBUILD_SERVER=0

backend_quality() (
  scripts/check-ignore.sh
  python3 scripts/check-backend.py
  python3 -m unittest discover -s scripts -v
  cd backend
  dotnet tool restore
  dotnet restore --locked-mode
  dotnet build --no-restore -m:2
  dotnet format --verify-no-changes --no-restore
)

frontend_quality() (
  cd frontend
  npm ci --no-audit
  node check-boundaries.mjs
  npm run lint
  npx --no-install prettier --check projects/*/src styles.scss check-boundaries.mjs check-print.mjs eslint.config.mjs
)

frontend_tests() (
  cd frontend
  mkdir -p test-results
  results=$(mktemp -d test-results/run.XXXXXXXX)
  for project in core ui-kit resume-components design-studio editor recipient; do
    npx --no-install ng build "$project"
    npx --no-install ng test "$project" --watch=false --reporters=default --reporters=junit \
      --output-file="$results/$project.xml" --coverage --coverage-reporters=cobertura
  done
  python3 ../scripts/check-results.py "$results" --angular
)

print_fixture() (
  cd frontend
  # Never reuse a browser binary, cache or profile from a previous run.
  mkdir -p artifacts
  stage=$(mktemp -d "$PWD/artifacts/print.XXXXXXXX")
  trap 'rm -rf "$stage"' EXIT
  env -i PATH="$PATH" HOME="$stage" TMPDIR="$stage" LC_ALL=C.UTF-8 \
    node --test check-print.mjs
)

case "${1:-all}" in
  backend-quality) backend_quality ;;
  backend-tests) scripts/test-backend.sh ;;
  frontend-quality) frontend_quality ;;
  frontend-tests) frontend_tests ;;
  print) print_fixture ;;
  security) scripts/check-security.sh ;;
  all)
    backend_quality
    scripts/test-backend.sh
    frontend_quality
    frontend_tests
    print_fixture
    scripts/check-security.sh
    ;;
  *) echo "Unknown verification stage: $1" >&2; exit 2 ;;
esac
