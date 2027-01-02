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
  npx --no-install prettier --check projects/*/src styles.scss check-boundaries.mjs check-components.mjs check-output.mjs check-print.mjs print-fonts.mjs print-runtime.mjs render-pdf.mjs check-pdf-worker.mjs check-delivery.mjs check-engagement.mjs delivery-browser.mjs check-resume-output.mjs output-corpus.mjs check-profile.mjs check-fork.mjs check-studio.mjs check-hosted.mjs check-public.mjs eslint.config.mjs ../fixtures/components-v1.json
)

frontend_tests() (
  cd frontend
  mkdir -p test-results
  results=$(mktemp -d test-results/run.XXXXXXXX)
  for project in core ui-kit resume-components design-studio editor; do
    npx --no-install ng build "$project"
    npx --no-install ng test "$project" --watch=false --reporters=default --reporters=junit \
      --output-file="$results/$project.xml" --coverage --coverage-reporters=cobertura
  done
  python3 ../scripts/check-results.py "$results" --angular
  browser_check check-profile.mjs
  browser_check check-fork.mjs
  browser_check check-studio.mjs
  browser_check check-hosted.mjs
  browser_check check-public.mjs
)

browser_check() (
  # Never reuse a browser binary, cache or profile from a previous run.
  mkdir -p artifacts
  stage=$(mktemp -d "$PWD/artifacts/browser.XXXXXXXX")
  trap 'rm -rf "$stage"' EXIT
  env -i PATH="$PATH" HOME="$stage" TMPDIR="$stage" LC_ALL=C.UTF-8 \
    node --test "$1"
)

component_checks() (
  cd frontend
  npx --no-install ng build resume-components
  npx --no-install ng build editor --base-href / --output-path dist/component-check \
    --browser projects/editor/src/app/checks/component-corpus/main.ts \
    --ts-config projects/editor/src/app/checks/component-corpus/tsconfig.json
  browser_check check-components.mjs
)

hosted_delivery() (
  bash deploy/package-renderer.sh
  (cd backend && dotnet tool restore && dotnet restore --locked-mode src/TailorFolio.Api)
  bash deploy/publish.sh
  bash deploy/test-package.sh --delivery
)

pdf_worker() (
  (cd backend && dotnet restore --locked-mode src/TailorFolio.RenderWorker &&
    dotnet build --no-restore src/TailorFolio.RenderWorker)
  cd frontend
  for project in core ui-kit resume-components design-studio editor; do
    npx --no-install ng build "$project"
  done
  npx --no-install ng build editor --configuration production,pdf
  browser_check check-pdf-worker.mjs
  browser_check check-resume-output.mjs
  (cd .. && hosted_delivery)
)

case "${1:-all}" in
  backend-quality) backend_quality ;;
  backend-tests) scripts/test-backend.sh ;;
  frontend-quality) frontend_quality ;;
  frontend-tests) frontend_tests ;;
  print) (cd frontend && browser_check check-print.mjs) ;;
  components) component_checks ;;
  pdf-worker) pdf_worker ;;
  hosted-delivery) hosted_delivery ;;
  security) scripts/check-security.sh ;;
  all)
    backend_quality
    scripts/test-backend.sh
    frontend_quality
    frontend_tests
    (cd frontend && browser_check check-print.mjs)
    component_checks
    pdf_worker
    scripts/check-security.sh
    ;;
  *) echo "Unknown verification stage: $1" >&2; exit 2 ;;
esac
